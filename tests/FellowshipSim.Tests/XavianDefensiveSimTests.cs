using System.Text.Json.Nodes;
using FellowshipSim.Core.APL;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Heroes.Xavian;
using FellowshipSim.Core.Import;
using FellowshipSim.Engine.Replay;
using Xunit.Abstractions;

namespace FellowshipSim.Tests;

public class XavianDefensiveSimTests(ITestOutputHelper output)
{
    private const int Fights = 500;

    private static readonly string[] Defensives = ["Solar Shield", "Decree of the Sun", "Shining Halo", "Brilliant Flash", "Brilliant Flare"];

    internal sealed record LogNumbers(double Seconds, double Dtps, double Required, double SelfHealingRaw, double OwnAbsorbed, double Dps,
        Dictionary<string, double> CastsPerMinute, double UnmitigatedDtps, Dictionary<string, double> DpsByAbility);

    internal sealed record SimNumbers(MonteCarloResult Result, double SelfHealingRaw, double OwnAbsorbed, Dictionary<string, double> CastsPerMinute);

    private readonly record struct DefensiveRun(MonteCarloResult Result, Dictionary<string, double> Casts);

    private static string FightPath(string file) => Path.Combine(TestPaths.RepositoryRoot, "data", "fights", file);

    internal static FightPartyMember XavianOf(byte[] raw) => FightParty.Read(raw).Members.Single(m => m.Hero == nameof(Xavian));

    internal static CharacterBuild BuildOf(byte[] raw, FightPartyMember player)
    {
        var events = JsonNode.Parse(raw)!["events"]!.AsArray();
        var info = events.First(e => (string?)e!["type"] == "combatantinfo" && (int?)e!["sourceID"] == player.ActorId)!.AsObject();
        return CharacterReader.FromCombatantInfo(info, player.Name, nameof(Xavian));
    }

    internal static LogNumbers LogOf(byte[] raw, FightPartyMember player)
    {
        var root = JsonNode.Parse(raw)!;
        var friendly = root["fight"]!["friendlyPlayers"]!.AsArray().Select(p => (int)p!).ToHashSet();
        var names = root["master_data"]!["abilities"]!.AsArray().ToDictionary(a => (int)a!["gameID"]!, a => (string?)a!["name"] ?? "");
        var seconds = ((long)root["fight"]!["endTime"]! - (long)root["fight"]!["startTime"]!) / 1000.0;
        var loss = 0.0;
        var other = 0.0;
        var own = 0.0;
        var heal = 0.0;
        var healRaw = 0.0;
        var dealt = 0.0;
        var unmitigated = 0.0;
        var byAbility = new Dictionary<string, double>();
        var casts = new Dictionary<string, double>();
        var actor = player.ActorId;
        foreach (var logEvent in root["events"]!.AsArray())
        {
            var type = (string)logEvent!["type"]!;
            var source = (int?)logEvent["sourceID"] ?? -1;
            var target = (int?)logEvent["targetID"] ?? -1;
            var ability = (int?)logEvent["abilityGameID"] ?? 0;
            var value = (double?)logEvent["amount"] ?? 0;
            if (type == "cast" && source == actor) casts[names.GetValueOrDefault(ability, "")] = casts.GetValueOrDefault(names.GetValueOrDefault(ability, "")) + 1;
            else if (type == "damage" && target == actor && !friendly.Contains(source))
            {
                var left = (double?)logEvent["targetResources"]?["absorb"] ?? 0;
                loss += left > 0 ? 0 : Math.Max(value - ((double?)logEvent["absorbed"] ?? 0), 0);
                unmitigated += (double?)logEvent["unmitigatedAmount"] ?? 0;
            }
            else if (type == "damage" && source == actor && !friendly.Contains(target))
            {
                dealt += value;
                var name = names.GetValueOrDefault(ability, "");
                byAbility[name] = byAbility.GetValueOrDefault(name) + value;
            }
            else if (type == "absorbed" && target == actor)
            {
                if (source == actor) own += value;
                else other += value;
            }
            else if (type == "heal" && source == actor && target == actor)
            {
                heal += value;
                healRaw += value + ((double?)logEvent["overheal"] ?? 0);
            }
        }
        return new LogNumbers(seconds, (loss + other) / seconds, (loss + other - heal) / seconds, healRaw / seconds, own / seconds,
            dealt / seconds, casts.ToDictionary(p => p.Key, p => p.Value * 60.0 / seconds), unmitigated / seconds,
            byAbility.ToDictionary(p => p.Key, p => p.Value / seconds));
    }

    internal static SimNumbers Sim(byte[] raw, string? actions = null, int fights = Fights)
    {
        var player = XavianOf(raw);
        var build = BuildOf(raw, player);
        using var document = WholeFight.ToDungeonFight(raw);
        var dungeon = DungeonReader.FromFight(document.RootElement);
        var importedHero = HeroImporter.Import(build);
        var options = new FightOptions(Dungeon: dungeon)
        {
            IncomingDamage = true,
            Party = [.. PartyReader.FromFight(raw, player.ActorId).Select(l => l.Resolve(importedHero.Stats.TotalStamina, importedHero.Stats.Armor))],
            Pattern = DamagePattern.Default with { Hits = PatternReader.FromFight(raw, player.ActorId) },
        };
        var lists = AplParser.ParseScript(actions ?? DefaultActionLists.Read(nameof(Xavian), DefaultActionLists.Names(nameof(Xavian))[0])!);
        var casts = new Dictionary<string, double>();
        var selfHealing = 0.0;
        var ownAbsorbed = 0.0;
        var sim = new MonteCarloSimulator(() =>
        {
            var hero = HeroImporter.Import(build);
            hero.OnCastCompleted += (ability, _, _) => { lock (casts) casts[ability.Name] = casts.GetValueOrDefault(ability.Name) + 1; };
            hero.OnHealingDone += (done, _, member, _) => { if (member.IsHero) lock (casts) selfHealing += done.Amount + done.Overheal; };
            hero.OnAbsorbed += (_, member, amount, _) => { if (member.IsHero) lock (casts) ownAbsorbed += amount; };
            return hero;
        }, lists);
        var result = sim.Run(SimTime.FromSeconds(dungeon.TimeLimitSeconds), fights, degreeOfParallelism: 4, fight: options);
        var seconds = result.DurationSeconds * result.Iterations;
        return new SimNumbers(result, selfHealing / seconds, ownAbsorbed / seconds, casts.ToDictionary(p => p.Key, p => p.Value * 60.0 / seconds));
    }

    private static readonly string[] DefensiveLines = ["/solar_shield", "/decree_of_the_sun", "/shining_halo", "/brilliant_flare"];

    [Fact]
    public void A_Training_Fights_Defensive_Abilities_Lower_External_Healing_Required()
    {
        const string file = "qrdKLXWa4yR81gHk_fight2.raw.json";
        if (!File.Exists(FightPath(file)))
        {
            output.WriteLine($"No {file} in data/fights.");
            return;
        }
        var raw = File.ReadAllBytes(FightPath(file));
        var build = BuildOf(raw, XavianOf(raw));
        var list = DefaultActionLists.Read(nameof(Xavian), DefaultActionLists.Names(nameof(Xavian))[0])!;
        var without = string.Join('\n', list.Split('\n').Where(l => !DefensiveLines.Any(d => l.StartsWith("actions+=" + d))));
        DefensiveRun Run(string actions)
        {
            var casts = new Dictionary<string, double>();
            var sim = new MonteCarloSimulator(() =>
            {
                var hero = HeroImporter.Import(build);
                hero.OnCastCompleted += (ability, _, _) => { lock (casts) casts[ability.Name] = casts.GetValueOrDefault(ability.Name) + 1; };
                return hero;
            }, AplParser.ParseScript(actions));
            var options = new FightOptions { IncomingDamage = true };
            return new DefensiveRun(sim.Run(SimTime.FromSeconds(300), Fights, degreeOfParallelism: 4, fight: options), casts);
        }
        var (with, casts) = Run(list);
        var (bare, _) = Run(without);
        output.WriteLine($"External healing required {with.MeanExternalHealingRequired:F1} with the defensive lines, {bare.MeanExternalHealingRequired:F1} without; DTPS {with.MeanDtps:F1} and {bare.MeanDtps:F1}");
        foreach (var name in Defensives) output.WriteLine($"  {name} casts a fight {casts.GetValueOrDefault(name) / Fights:F2}");
        foreach (var name in Defensives.Where(n => n != "Brilliant Flare")) Assert.True(casts.GetValueOrDefault(name) > 0, $"{name} is not cast");
        Assert.True(with.MeanExternalHealingRequired < bare.MeanExternalHealingRequired);
    }

    public static TheoryData<string> Files => new() { "JwTgytkjcd3YmxWH_fight19.raw.json", "JwTgytkjcd3YmxWH_fight25.raw.json", "Vab4Ay9KRgfHTkXw_fight7.raw.json" };

    [Theory]
    [MemberData(nameof(Files))]
    public void A_Sim_Of_A_Logged_Fight_Beside_Its_Log(string file)
    {
        if (!File.Exists(FightPath(file)))
        {
            output.WriteLine($"No {file} in data/fights.");
            return;
        }
        var raw = File.ReadAllBytes(FightPath(file));
        var log = LogOf(raw, XavianOf(raw));
        var sim = Sim(raw);
        var result = sim.Result;
        output.WriteLine($"{file}: {result.Iterations} fights of {result.DurationSeconds:F1} s (log {log.Seconds:F1} s)");
        output.WriteLine($"  RATIO external healing required {result.MeanExternalHealingRequired:F1} against L + X - H {log.Required:F1}: {result.MeanExternalHealingRequired / log.Required:F3}");
        output.WriteLine($"  RATIO DTPS {result.MeanDtps:F1} against L + X {log.Dtps:F1}: {result.MeanDtps / log.Dtps:F3}");
        output.WriteLine($"  RATIO raw self-healing {sim.SelfHealingRaw:F1} against {log.SelfHealingRaw:F1}: {sim.SelfHealingRaw / log.SelfHealingRaw:F3}");
        output.WriteLine($"  RATIO own absorbs {sim.OwnAbsorbed:F1} against O {log.OwnAbsorbed:F1}: {sim.OwnAbsorbed / log.OwnAbsorbed:F3}");
        output.WriteLine($"  RATIO DPS {result.MeanDps:F1} against {log.Dps:F1}: {result.MeanDps / log.Dps:F3}");
        output.WriteLine($"  deaths a fight {result.Deaths?.Deaths:F2}");
        foreach (var (name, perMinute) in log.CastsPerMinute.OrderByDescending(p => p.Value).Where(p => p.Value >= 0.3))
            output.WriteLine($"  CASTS {name} {sim.CastsPerMinute.GetValueOrDefault(name):F2} against {perMinute:F2}: {sim.CastsPerMinute.GetValueOrDefault(name) / perMinute:F2}");
        output.WriteLine($"  unmitigated DTPS {result.MeanUnmitigatedDtps:F1} against {log.UnmitigatedDtps:F1}: {result.MeanUnmitigatedDtps / log.UnmitigatedDtps:F3}");
        foreach (var ability in result.Abilities.Take(16)) output.WriteLine($"  damage {ability.Name} {ability.Dps:F1} against {log.DpsByAbility.GetValueOrDefault(ability.Name):F1}");
        foreach (var name in Defensives.Concat(["Interrupt", "Taunt", "Aura of Solace"]))
            output.WriteLine($"  {name} casts a minute {sim.CastsPerMinute.GetValueOrDefault(name):F2} against {log.CastsPerMinute.GetValueOrDefault(name):F2}");
    }
}
