using System.Collections.Concurrent;
using System.Text.Json;
using System.Text.Json.Nodes;
using FellowshipSim.Core.APL;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Import;
using FellowshipSim.Engine;
using FellowshipSim.Engine.Replay;
using Xunit.Abstractions;

namespace FellowshipSim.Tests;

/// <summary>
/// Sims of Aeona with her default action list against the logs (WP15's Checks): three imported fights of the dungeons with
/// a measured enemy run, each with its log's character, party and dungeon, 500 fights at 4 threads; and a training fight with
/// the default damage pattern. AEONA_SIM=1 runs them (AEONA_SIM_DEATHS=0 with no deaths); the rows go to data/research/tank-healer/wp15-aeona/sims.txt. MeanHps
/// leaves Aura of Deferred Fate's staggered parts (1002739) out on both sides; two rows of their own compare them and the
/// Stagger ticks (1002696) on the members. The members' unmitigated damage taken leaves the Stagger ticks out on both sides (a
/// player's source).
/// </summary>
public class AeonaSimTests(ITestOutputHelper output)
{
    private const int Fights = 500;
    private const int Threads = 4;

    /// <summary>Aeona's whole-fight files in Cithrel's Fall and Empyrean Sands, with her actor ID.</summary>
    public static TheoryData<string, int> ImportedFights => new()
    {
        { "Hzc78X3TFPvMVnhb_fight3.raw.json", 32 },
        { "PFtrX9RZJxmv1QfT_fight2.raw.json", 22 },
        { "WcTBrQNX46m9axqP_fight12.raw.json", 68 },
    };

    private const int StaggeredLogId = 1002739, StaggerTickLogId = 1002696;

    [Theory]
    [MemberData(nameof(ImportedFights))]
    public void An_Imported_Fight_Sims_As_Its_Log(string file, int aeona)
    {
        string path = Path.Combine(TestPaths.RepositoryRoot, "data", "fights", file);
        if (Environment.GetEnvironmentVariable("AEONA_SIM") != "1" || !File.Exists(path))
        {
            output.WriteLine($"AEONA_SIM is not 1 or there is no {file}.");
            return;
        }
        byte[] raw = File.ReadAllBytes(path);
        var log = LogSide.Read(raw, aeona);
        var build = CharacterReader.FromCombatantInfo(log.Combatant, log.Name, "Aeona");
        string actions = DefaultActionLists.Read("Aeona", DefaultActionLists.DefaultName)!;
        // AEONA_SIM_DEATHS=0 runs the fights with no deaths, as the enemy measure does.
        bool deaths = Environment.GetEnvironmentVariable("AEONA_SIM_DEATHS") != "0";
        var settings = new SimSettings(Fights, 0, DegreeOfParallelism: Threads, IncomingDamage: true, Deaths: deaths);
        var profile = SimProfile.FromFight(new SimcProfile(build, actions), settings, raw, aeona);
        var casts = new ConcurrentDictionary<string, int>();
        var effects = new ConcurrentDictionary<int, double>();
        var sim = new MonteCarloSimulator(() =>
        {
            var hero = HeroImporter.Import(build);
            hero.OnCastCompleted += (ability, _, _) => casts.AddOrUpdate(ability.Name, 1, (_, n) => n + 1);
            hero.OnMemberEffect += (id, _, amount, _) => effects.AddOrUpdate(id, amount, (_, sum) => sum + amount);
            return hero;
        }, AplParser.ParseScript(actions));
        var result = sim.Run(SimTime.FromSeconds(profile.Settings.Dungeon!.TimeLimitSeconds), Fights, 1, 1, Threads,
            fight: profile.Settings.FightFor(profile.Profile));
        double seconds = result.DurationSeconds * result.Iterations;

        var rows = new List<(string Check, double Sim, double Log, double Limit)>
        {
            ("MeanHps (healing + absorbed)", result.MeanHps ?? 0, log.Hps, 0.20),
            ("MeanRawHps", result.MeanRawHps ?? 0, log.RawHps, 0.15),
            ("DPS", result.MeanDps, log.Dps, 0.15),
            ("staggered a second (1002739)", effects.GetValueOrDefault(StaggeredLogId) / seconds, log.StaggeredPerSecond, 0.20),
            ("Stagger ticks a second (1002696)", effects.GetValueOrDefault(StaggerTickLogId) / seconds, log.StaggerTicksPerSecond, 0.20),
        };
        foreach (var (name, perMinute) in log.CastsPerMinute.Where(c => c.Value >= 0.5))
            rows.Add(($"casts a minute: {name}", casts.GetValueOrDefault(name) / seconds * 60.0, perMinute, 0.25));
        var byMember = result.PartyDamageTaken?.ByMember ?? [];
        foreach (var (name, perSecond) in log.UnmitigatedTakenPerSecond)
            rows.Add(($"unmitigated taken a second: {name}", byMember.FirstOrDefault(r => r.Name == name)?.Unmitigated / result.DurationSeconds ?? 0, perSecond, 0.15));
        double simDeaths = (result.PartyDeaths?.Members.Sum(m => m.Deaths) ?? 0);
        var lines = new List<string> { $"{file}{(deaths ? "" : " (no deaths)")}: {result.Iterations} fights of {result.DurationSeconds:F0} s (log {log.Seconds:F0} s)" };
        foreach (var (check, simValue, logValue, limit) in rows)
        {
            double ratio = logValue == 0 ? 0 : simValue / logValue;
            lines.Add($"  {check,-48} sim {simValue,12:N1} log {logValue,12:N1} ratio {ratio,6:F3} {(Math.Abs(ratio - 1) <= limit ? "pass" : "FAIL")}");
        }
        lines.Add("  sim casts a minute: " + string.Join(", ", casts.OrderByDescending(c => c.Value)
            .Select(c => FormattableString.Invariant($"{c.Key} {c.Value / seconds * 60.0:F1}"))));
        lines.Add($"  party deaths a fight                          sim {simDeaths,12:F2} log {log.Deaths,12:F0} {(Math.Abs(simDeaths - log.Deaths) <= 1 ? "pass" : "FAIL")}");
        foreach (var line in lines) output.WriteLine(line);
        File.AppendAllLines(Path.Combine(TestPaths.RepositoryRoot, "data", "research", "tank-healer", "wp15-aeona", "sims.txt"), lines);
    }

    [Fact]
    public void A_Training_Fight_With_The_Damage_Pattern_Has_Its_Share_Of_Fights_With_No_Death()
    {
        if (Environment.GetEnvironmentVariable("AEONA_SIM") != "1") return;
        var profile = SimcProfile.Load(Path.Combine(TestPaths.RepositoryRoot, "data", "profiles", "Aeona", "levinhuk_chrono_trigger.simc"));
        string actions = DefaultActionLists.Read("Aeona", DefaultActionLists.DefaultName)!;
        var settings = new SimSettings(Fights, 300, DegreeOfParallelism: Threads, IncomingDamage: true, Deaths: true);
        var fightsWithDeath = new ConcurrentDictionary<object, byte>();
        var sim = new MonteCarloSimulator(() =>
        {
            var hero = HeroImporter.Import(profile.Build);
            hero.FightBegun += ctx =>
            {
                var fight = new object();
                // The party is made after the fight begins: every member is there at the fight's first event.
                ctx.Schedule(SimTime.Zero, c =>
                {
                    foreach (var member in c.Party) member.Died += (_, _) => fightsWithDeath.TryAdd(fight, 0);
                }, "Party deaths");
            };
            return hero;
        }, AplParser.ParseScript(actions));
        var result = sim.Run(SimTime.FromSeconds(300), Fights, 1, 1, Threads, fight: settings.FightFor(profile with { ActionList = actions }));
        double share = 1.0 - fightsWithDeath.Count / (double)result.Iterations;
        var line = $"training fight, default damage pattern: {result.Iterations} fights, no death in {share:P1}, deaths a fight {(result.Deaths?.Deaths ?? 0) + (result.PartyDeaths?.Members.Sum(m => m.Deaths) ?? 0):F2}, MeanHps {result.MeanHps:N0}, DPS {result.MeanDps:N0}";
        output.WriteLine(line);
        File.AppendAllLines(Path.Combine(TestPaths.RepositoryRoot, "data", "research", "tank-healer", "wp15-aeona", "sims.txt"), [line]);
        // A printed comparison: with the damage pattern of generic hits at difficulty 47 and each member's own terms, a fight
        // with no death is no rule of the default list (Aeona and Vigour 0.2%, Sylvie 6.2% of 500 fights).
    }

    /// <summary>The log's numbers of Aeona and her party over the fight's seconds.</summary>
    private sealed record LogSide(JsonObject Combatant, double Seconds, double Hps, double RawHps, double Dps, double Deaths,
        Dictionary<string, double> CastsPerMinute, Dictionary<string, double> UnmitigatedTakenPerSecond, double StaggeredPerSecond,
        double StaggerTicksPerSecond, string Name)
    {
        public static LogSide Read(byte[] raw, int aeona)
        {
            using var doc = JsonDocument.Parse(raw, new JsonDocumentOptions { MaxDepth = 256 });
            var root = doc.RootElement;
            var fight = root.GetProperty("fight");
            double seconds = (fight.GetProperty("endTime").GetInt64() - fight.GetProperty("startTime").GetInt64()) / 1000.0;
            var players = fight.GetProperty("friendlyPlayers").EnumerateArray().Select(p => p.GetInt32()).ToHashSet();
            var names = root.GetProperty("master_data").GetProperty("actors").EnumerateArray()
                .ToDictionary(a => a.GetProperty("id").GetInt32(), a => a.GetProperty("name").GetString() ?? "");
            var abilities = root.GetProperty("master_data").GetProperty("abilities").EnumerateArray()
                .ToDictionary(a => a.GetProperty("gameID").GetInt32(), a => a.GetProperty("name").GetString() ?? "");
            JsonObject? combatant = null;
            double amount = 0, raw2 = 0, absorbed = 0, applied = 0, damage = 0, deaths = 0, staggered = 0, ticks = 0;
            var casts = new Dictionary<string, int>();
            var taken = new LoggedUnmitigatedTaken();
            foreach (var e in root.GetProperty("events").EnumerateArray())
            {
                string type = e.GetProperty("type").GetString()!;
                int source = e.TryGetProperty("sourceID", out var s) ? s.GetInt32() : -1;
                int target = e.TryGetProperty("targetID", out var t) ? t.GetInt32() : -1;
                double Num(string key) => e.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetDouble() : 0;
                switch (type)
                {
                    case "combatantinfo" when source == aeona:
                        combatant = JsonNode.Parse(e.GetRawText())!.AsObject();
                        break;
                    case "heal" when source == aeona:
                        amount += Num("amount");
                        raw2 += Num("amount") + Num("overheal");
                        break;
                    case "absorbed" when source == aeona && e.GetProperty("abilityGameID").GetInt32() == StaggeredLogId:
                        staggered += Num("amount");
                        break;
                    case "absorbed" when source == aeona:
                        absorbed += Num("amount");
                        break;
                    case "applybuff" when source == aeona && e.TryGetProperty("absorb", out _):
                        applied += Num("absorb");
                        break;
                    case "damage" when e.GetProperty("abilityGameID").GetInt32() == StaggerTickLogId && players.Contains(target):
                    {
                        // The tick after mitigation: absorbed plus the health lost (LoggedHit.HealthLost), since the log's
                        // amount has the absorbed part in it.
                        double left = e.TryGetProperty("targetResources", out var tr) && tr.TryGetProperty("absorb", out var pool)
                            && pool.ValueKind == JsonValueKind.Number ? pool.GetDouble() : 0;
                        ticks += Num("absorbed") + (left > 0 ? 0 : Math.Max(Num("amount") - Num("absorbed"), 0));
                        break;
                    }
                    case "damage" when source == aeona && !players.Contains(target):
                        damage += Num("amount");
                        break;
                    case "damage" when players.Contains(target) && !players.Contains(source):
                        string member = names.GetValueOrDefault(target, "?");
                        taken.Add(member, e.GetProperty("abilityGameID").GetInt32(), e);
                        break;
                    case "death" when players.Contains(target):
                        deaths++;
                        break;
                    case "cast" when source == aeona && !(e.TryGetProperty("fake", out var f) && f.GetBoolean()):
                        string ability = abilities.GetValueOrDefault(e.GetProperty("abilityGameID").GetInt32(), "?");
                        casts[ability] = casts.GetValueOrDefault(ability) + 1;
                        break;
                }
            }
            return new LogSide(combatant ?? throw new ArgumentException("no combatantinfo for Aeona"), seconds, (amount + absorbed) / seconds,
                (raw2 + applied) / seconds, damage / seconds, deaths, casts.ToDictionary(c => c.Key, c => c.Value / seconds * 60.0),
                taken.PerSecond(seconds), staggered / seconds, ticks / seconds, names.GetValueOrDefault(aeona, "Aeona"));
        }
    }
}
