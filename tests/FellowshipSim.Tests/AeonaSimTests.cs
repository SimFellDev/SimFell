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

public class AeonaSimTests(ITestOutputHelper output)
{
    private const int Fights = 500;
    private const int Threads = 4;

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
        var path = Path.Combine(TestPaths.RepositoryRoot, "data", "fights", file);
        if (Environment.GetEnvironmentVariable("AEONA_SIM") != "1" || !File.Exists(path))
        {
            output.WriteLine($"AEONA_SIM is not 1 or there is no {file}.");
            return;
        }
        var raw = File.ReadAllBytes(path);
        var log = LogSide.Read(raw, aeona);
        var build = CharacterReader.FromCombatantInfo(log.Combatant, log.Name, "Aeona");
        var actions = DefaultActionLists.Read("Aeona", DefaultActionLists.DefaultName)!;
        var deaths = Environment.GetEnvironmentVariable("AEONA_SIM_DEATHS") != "0";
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
        var seconds = result.DurationSeconds * result.Iterations;

        var rows = new List<CheckRow>
        {
            new CheckRow("MeanHps (healing + absorbed)", result.MeanHps ?? 0, log.Hps, 0.20),
            new CheckRow("MeanRawHps", result.MeanRawHps ?? 0, log.RawHps, 0.15),
            new CheckRow("DPS", result.MeanDps, log.Dps, 0.15),
            new CheckRow("staggered a second (1002739)", effects.GetValueOrDefault(StaggeredLogId) / seconds, log.StaggeredPerSecond, 0.20),
            new CheckRow("Stagger ticks a second (1002696)", effects.GetValueOrDefault(StaggerTickLogId) / seconds, log.StaggerTicksPerSecond, 0.20),
        };
        foreach (var (name, perMinute) in log.CastsPerMinute.Where(c => c.Value >= 0.5))
            rows.Add(new CheckRow($"casts a minute: {name}", casts.GetValueOrDefault(name) / seconds * 60.0, perMinute, 0.25));
        var byMember = result.PartyDamageTaken?.ByMember ?? [];
        foreach (var (name, perSecond) in log.UnmitigatedTakenPerSecond)
            rows.Add(new CheckRow($"unmitigated taken a second: {name}", byMember.FirstOrDefault(r => r.Name == name)?.Unmitigated / result.DurationSeconds ?? 0, perSecond, 0.15));
        var simDeaths = (result.PartyDeaths?.Members.Sum(m => m.Deaths) ?? 0);
        var lines = new List<string> { $"{file}{(deaths ? "" : " (no deaths)")}: {result.Iterations} fights of {result.DurationSeconds:F0} s (log {log.Seconds:F0} s)" };
        foreach (var (check, simValue, logValue, limit) in rows)
        {
            var ratio = logValue == 0 ? 0 : simValue / logValue;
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
        var actions = DefaultActionLists.Read("Aeona", DefaultActionLists.DefaultName)!;
        var settings = new SimSettings(Fights, 300, DegreeOfParallelism: Threads, IncomingDamage: true, Deaths: true);
        var fightsWithDeath = new ConcurrentDictionary<object, byte>();
        var sim = new MonteCarloSimulator(() =>
        {
            var hero = HeroImporter.Import(profile.Build);
            hero.FightBegun += ctx =>
            {
                var fight = new object();
                ctx.Schedule(SimTime.Zero, c =>
                {
                    foreach (var member in c.Party) member.Died += (_, _) => fightsWithDeath.TryAdd(fight, 0);
                }, "Party deaths");
            };
            return hero;
        }, AplParser.ParseScript(actions));
        var result = sim.Run(SimTime.FromSeconds(300), Fights, 1, 1, Threads, fight: settings.FightFor(profile with { ActionList = actions }));
        var share = 1.0 - fightsWithDeath.Count / (double)result.Iterations;
        var line = $"training fight, default damage pattern: {result.Iterations} fights, no death in {share:P1}, deaths a fight {(result.Deaths?.Deaths ?? 0) + (result.PartyDeaths?.Members.Sum(m => m.Deaths) ?? 0):F2}, MeanHps {result.MeanHps:N0}, DPS {result.MeanDps:N0}";
        output.WriteLine(line);
        File.AppendAllLines(Path.Combine(TestPaths.RepositoryRoot, "data", "research", "tank-healer", "wp15-aeona", "sims.txt"), [line]);
    }

    private sealed record LogSide(JsonObject Combatant, double Seconds, double Hps, double RawHps, double Dps, double Deaths,
        Dictionary<string, double> CastsPerMinute, Dictionary<string, double> UnmitigatedTakenPerSecond, double StaggeredPerSecond,
        double StaggerTicksPerSecond, string Name)
    {
        public static LogSide Read(byte[] raw, int aeona)
        {
            using var doc = JsonDocument.Parse(raw, new JsonDocumentOptions { MaxDepth = 256 });
            var root = doc.RootElement;
            var fight = root.GetProperty("fight");
            var seconds = (fight.GetProperty("endTime").GetInt64() - fight.GetProperty("startTime").GetInt64()) / 1000.0;
            var players = fight.GetProperty("friendlyPlayers").EnumerateArray().Select(p => p.GetInt32()).ToHashSet();
            var names = root.GetProperty("master_data").GetProperty("actors").EnumerateArray()
                .ToDictionary(a => a.GetProperty("id").GetInt32(), a => a.GetProperty("name").GetString() ?? "");
            var abilities = root.GetProperty("master_data").GetProperty("abilities").EnumerateArray()
                .ToDictionary(a => a.GetProperty("gameID").GetInt32(), a => a.GetProperty("name").GetString() ?? "");
            JsonObject? combatant = null;
            var amount = 0.0;
            var rawHealing = 0.0;
            var absorbed = 0.0;
            var applied = 0.0;
            var damage = 0.0;
            var deaths = 0.0;
            var staggered = 0.0;
            var ticks = 0.0;
            var casts = new Dictionary<string, int>();
            var taken = new LoggedUnmitigatedTaken();
            foreach (var logEvent in root.GetProperty("events").EnumerateArray())
            {
                var type = logEvent.GetProperty("type").GetString()!;
                var source = logEvent.TryGetProperty("sourceID", out var sourceId) ? sourceId.GetInt32() : -1;
                var target = logEvent.TryGetProperty("targetID", out var targetId) ? targetId.GetInt32() : -1;
                double Num(string key) => logEvent.TryGetProperty(key, out var value) && value.ValueKind == JsonValueKind.Number ? value.GetDouble() : 0;
                switch (type)
                {
                    case "combatantinfo" when source == aeona:
                        combatant = JsonNode.Parse(logEvent.GetRawText())!.AsObject();
                        break;
                    case "heal" when source == aeona:
                        amount += Num("amount");
                        rawHealing += Num("amount") + Num("overheal");
                        break;
                    case "absorbed" when source == aeona && logEvent.GetProperty("abilityGameID").GetInt32() == StaggeredLogId:
                        staggered += Num("amount");
                        break;
                    case "absorbed" when source == aeona:
                        absorbed += Num("amount");
                        break;
                    case "applybuff" when source == aeona && logEvent.TryGetProperty("absorb", out _):
                        applied += Num("absorb");
                        break;
                    case "damage" when logEvent.GetProperty("abilityGameID").GetInt32() == StaggerTickLogId && players.Contains(target):
                    {
                        var left = logEvent.TryGetProperty("targetResources", out var targetResources) && targetResources.TryGetProperty("absorb", out var pool)
                            && pool.ValueKind == JsonValueKind.Number ? pool.GetDouble() : 0;
                        ticks += Num("absorbed") + LoggedHit.HealthLostOf(Num("amount"), Num("absorbed"), left);
                        break;
                    }
                    case "damage" when source == aeona && !players.Contains(target):
                        damage += Num("amount");
                        break;
                    case "damage" when players.Contains(target) && !players.Contains(source):
                        var member = names.GetValueOrDefault(target, "?");
                        taken.Add(member, logEvent.GetProperty("abilityGameID").GetInt32(), logEvent);
                        break;
                    case "death" when players.Contains(target):
                        deaths++;
                        break;
                    case "cast" when source == aeona && !(logEvent.TryGetProperty("fake", out var fake) && fake.GetBoolean()):
                        var ability = abilities.GetValueOrDefault(logEvent.GetProperty("abilityGameID").GetInt32(), "?");
                        casts[ability] = casts.GetValueOrDefault(ability) + 1;
                        break;
                }
            }
            return new LogSide(combatant ?? throw new ArgumentException("no combatantinfo for Aeona"), seconds, (amount + absorbed) / seconds,
                (rawHealing + applied) / seconds, damage / seconds, deaths, casts.ToDictionary(c => c.Key, c => c.Value / seconds * 60.0),
                taken.PerSecond(seconds), staggered / seconds, ticks / seconds, names.GetValueOrDefault(aeona, "Aeona"));
        }
    }
}
