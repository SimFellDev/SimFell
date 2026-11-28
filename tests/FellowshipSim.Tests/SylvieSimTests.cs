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
/// Sims of Sylvie with her default action list against the logs (WP15's Checks): three imported fights of the dungeons with
/// a measured enemy run, each with its log's character, party and dungeon, 500 fights at 4 threads; and a training fight with
/// the default damage pattern. SYLVIE_SIM=1 runs them; the rows go to data/research/tank-healer/wp15-sylvie/sims.txt.
/// </summary>
public class SylvieSimTests(ITestOutputHelper output)
{
    private const int Fights = 500;
    private const int Threads = 4;

    /// <summary>Sylvie's whole-fight files in Cithrel's Fall and Empyrean Sands, with her actor ID.</summary>
    public static TheoryData<string, int> ImportedFights => new()
    {
        { "p8VJDcBdxa7ghqG3_fight124.raw.json", 5 },
        { "xkGbdm8aNDwTcgjF_fight17.raw.json", 4 },
        { "d1LvbCpBWXRM8Hcm_fight14.raw.json", 4 },
    };

    [Theory]
    [MemberData(nameof(ImportedFights))]
    public void An_Imported_Fight_Sims_As_Its_Log(string file, int sylvie)
    {
        string path = Path.Combine(TestPaths.RepositoryRoot, "data", "fights", file);
        if (Environment.GetEnvironmentVariable("SYLVIE_SIM") != "1" || !File.Exists(path))
        {
            output.WriteLine($"SYLVIE_SIM is not 1 or there is no {file}.");
            return;
        }
        byte[] raw = File.ReadAllBytes(path);
        var log = LogSide.Read(raw, sylvie);
        var build = CharacterReader.FromCombatantInfo(log.Combatant, log.Name, "Sylvie");
        string actions = DefaultActionLists.Read("Sylvie", DefaultActionLists.DefaultName)!;
        // SYLVIE_SIM_DEATHS=0 runs the fights with no deaths, as the enemy measure does.
        bool deaths = Environment.GetEnvironmentVariable("SYLVIE_SIM_DEATHS") != "0";
        var settings = new SimSettings(Fights, 0, DegreeOfParallelism: Threads, IncomingDamage: true, Deaths: deaths);
        var profile = SimProfile.FromFight(new SimcProfile(build, actions), settings, raw, sylvie);
        var casts = new ConcurrentDictionary<string, int>();
        var sim = new MonteCarloSimulator(() =>
        {
            var hero = HeroImporter.Import(build);
            hero.OnCastCompleted += (ability, _, _) => casts.AddOrUpdate(ability.Name, 1, (_, n) => n + 1);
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
        };
        foreach (var (name, perMinute) in log.CastsPerMinute.Where(c => c.Value >= 0.5))
            rows.Add(($"casts a minute: {name}", casts.GetValueOrDefault(name) / seconds * 60.0, perMinute, 0.25));
        var byMember = result.PartyDamageTaken?.ByMember ?? [];
        foreach (var (name, perSecond) in log.UnmitigatedTakenPerSecond)
            rows.Add(($"unmitigated taken a second: {name}", byMember.FirstOrDefault(r => r.Name == name)?.Unmitigated / result.DurationSeconds ?? 0, perSecond, 0.15));
        double simDeaths = (result.PartyDeaths?.Members.Sum(m => m.Deaths) ?? 0);
        var lines = new List<string> { $"{file}{(deaths ? "" : " (no deaths)")}: {result.Iterations} fights of {result.DurationSeconds:F0} s (log {log.Seconds:F0} s)" };
        foreach (var h in (result.Healing ?? []).OrderByDescending(h => h.Amount + h.Overheal).Take(8))
            lines.Add($"  heal {h.Name,-30} sim raw a second {(h.Amount + h.Overheal) / result.DurationSeconds,10:N1} log {log.RawHealPerSecond.GetValueOrDefault(h.Name),10:N1}");
        foreach (var r in (result.PartyDamageTaken?.ByAbility ?? []).OrderByDescending(r => r.Unmitigated).Take(5))
            lines.Add($"  taken {r.Name,-30} ({r.Creature}) unmitigated a second {r.Unmitigated / result.DurationSeconds,10:N1}");
        foreach (var (check, simValue, logValue, limit) in rows)
        {
            double ratio = logValue == 0 ? 0 : simValue / logValue;
            lines.Add($"  {check,-48} sim {simValue,12:N1} log {logValue,12:N1} ratio {ratio,6:F3} {(Math.Abs(ratio - 1) <= limit ? "pass" : "FAIL")}");
        }
        lines.Add($"  party deaths a fight                           sim {simDeaths,12:F2} log {log.Deaths,12:F0} {(Math.Abs(simDeaths - log.Deaths) <= 1 ? "pass" : "FAIL")}");
        foreach (var line in lines) output.WriteLine(line);
        File.AppendAllLines(Path.Combine(TestPaths.RepositoryRoot, "data", "research", "tank-healer", "wp15-sylvie", "sims.txt"), lines);
    }

    [Fact]
    public void A_Training_Fight_With_The_Damage_Pattern_Has_Its_Share_Of_Fights_With_No_Death()
    {
        if (Environment.GetEnvironmentVariable("SYLVIE_SIM") != "1") return;
        var profile = SimcProfile.Load(Path.Combine(TestPaths.RepositoryRoot, "data", "profiles", "Sylvie", "onetoomany_unyielding_bloom.simc"));
        string actions = DefaultActionLists.Read("Sylvie", DefaultActionLists.DefaultName)!;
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
        File.AppendAllLines(Path.Combine(TestPaths.RepositoryRoot, "data", "research", "tank-healer", "wp15-sylvie", "sims.txt"), [line]);
        // A printed comparison: with the damage pattern of generic hits at difficulty 47 and each member's own terms, a fight
        // with no death is no rule of the default list (Aeona and Vigour 0.2%, Sylvie 6.2% of 500 fights).
    }

    /// <summary>The log's numbers of Sylvie and her party over the fight's seconds.</summary>
    private sealed record LogSide(JsonObject Combatant, string Name, Dictionary<string, double> RawHealPerSecond, double Seconds, double Hps, double RawHps, double Dps, double Deaths,
        Dictionary<string, double> CastsPerMinute, Dictionary<string, double> UnmitigatedTakenPerSecond)
    {
        public static LogSide Read(byte[] raw, int sylvie)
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
            double amount = 0, raw2 = 0, absorbed = 0, applied = 0, damage = 0, deaths = 0;
            var casts = new Dictionary<string, int>();
            var heals = new Dictionary<string, double>();
            var taken = new LoggedUnmitigatedTaken();
            foreach (var e in root.GetProperty("events").EnumerateArray())
            {
                string type = e.GetProperty("type").GetString()!;
                int source = e.TryGetProperty("sourceID", out var s) ? s.GetInt32() : -1;
                int target = e.TryGetProperty("targetID", out var t) ? t.GetInt32() : -1;
                double Num(string key) => e.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetDouble() : 0;
                switch (type)
                {
                    case "combatantinfo" when source == sylvie:
                        combatant = JsonNode.Parse(e.GetRawText())!.AsObject();
                        break;
                    case "heal" when source == sylvie:
                        amount += Num("amount");
                        raw2 += Num("amount") + Num("overheal");
                        string heal = abilities.GetValueOrDefault(e.GetProperty("abilityGameID").GetInt32(), "?");
                        heals[heal] = heals.GetValueOrDefault(heal) + Num("amount") + Num("overheal");
                        break;
                    case "absorbed" when source == sylvie:
                        absorbed += Num("amount");
                        break;
                    case "applybuff" or "refreshbuff" when source == sylvie && e.TryGetProperty("absorb", out _):
                        applied += Num("absorb");
                        break;
                    case "damage" when source == sylvie && !players.Contains(target):
                        damage += Num("amount");
                        break;
                    case "damage" when players.Contains(target) && !players.Contains(source):
                        string member = names.GetValueOrDefault(target, "?");
                        taken.Add(member, e.GetProperty("abilityGameID").GetInt32(), e);
                        break;
                    case "death" when players.Contains(target):
                        deaths++;
                        break;
                    case "cast" when source == sylvie && !(e.TryGetProperty("fake", out var f) && f.GetBoolean()):
                        string ability = abilities.GetValueOrDefault(e.GetProperty("abilityGameID").GetInt32(), "?");
                        casts[ability] = casts.GetValueOrDefault(ability) + 1;
                        break;
                }
            }
            return new LogSide(combatant ?? throw new ArgumentException("no combatantinfo for Sylvie"), names.GetValueOrDefault(sylvie, "Sylvie"),
                heals.ToDictionary(h => h.Key, h => h.Value / seconds), seconds, (amount + absorbed) / seconds,
                (raw2 + applied) / seconds, damage / seconds, deaths, casts.ToDictionary(c => c.Key, c => c.Value / seconds * 60.0),
                taken.PerSecond(seconds));
        }
    }
}
