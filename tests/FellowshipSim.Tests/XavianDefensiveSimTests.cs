using System.Text.Json.Nodes;
using FellowshipSim.Core.APL;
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

    private readonly record struct DefensiveRun(MonteCarloResult Result, Dictionary<string, double> Casts);

    private static string FightPath(string file) => Path.Combine(TestPaths.RepositoryRoot, "data", "fights", file);

    internal static FightPartyMember XavianOf(byte[] raw) => FightParty.Read(raw).Members.Single(m => m.Hero == nameof(Xavian));

    internal static CharacterBuild BuildOf(byte[] raw, FightPartyMember player)
    {
        var events = JsonNode.Parse(raw)!["events"]!.AsArray();
        var info = events.First(e => (string?)e!["type"] == "combatantinfo" && (int?)e!["sourceID"] == player.ActorId)!.AsObject();
        return CharacterReader.FromCombatantInfo(info, player.Name, nameof(Xavian));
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
            return new DefensiveRun(sim.Run(SimTime.FromSeconds(300), Fights, degreeOfParallelism: 4, fight: options, seeds: FightSeeds.Of(1)), casts);
        }
        var (with, casts) = Run(list);
        var (bare, _) = Run(without);
        output.WriteLine($"External healing required {with.MeanExternalHealingRequired:F1} with the defensive lines, {bare.MeanExternalHealingRequired:F1} without; DTPS {with.MeanDtps:F1} and {bare.MeanDtps:F1}");
        foreach (var name in Defensives) output.WriteLine($"  {name} casts a fight {casts.GetValueOrDefault(name) / Fights:F2}");
        foreach (var name in Defensives.Where(n => n != "Brilliant Flare")) Assert.True(casts.GetValueOrDefault(name) > 0, $"{name} is not cast");
        Assert.True(with.MeanExternalHealingRequired < bare.MeanExternalHealingRequired);
    }
}
