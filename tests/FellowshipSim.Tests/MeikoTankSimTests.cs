using System.Collections.Concurrent;
using System.Text.Json;
using FellowshipSim.Core.APL;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Heroes.Meiko.Abilities;
using FellowshipSim.Core.Import;
using FellowshipSim.Engine.Replay;
using Xunit.Abstractions;

namespace FellowshipSim.Tests;

public class MeikoTankSimTests(ITestOutputHelper output)
{
    private const int Fights = 500;
    private const int Threads = 4;


    private readonly record struct Defensive(int Id, string Name);

    private readonly record struct ExternalHealing(double External, Dictionary<int, double> Casts);

    private static readonly Defensive[] Defensives =
    [
        new(StoneShield.AbilityId, StoneShield.AbilityName),
        new(Serenity.AbilityId, Serenity.AbilityName),
        new(TwinSoulsBulwark.AbilityId, TwinSoulsBulwark.AbilityName),
        new(SpiritedVortex.AbilityId, SpiritedVortex.AbilityName),
        new(DoublePalmStrike.AbilityId, DoublePalmStrike.AbilityName),
    ];

    [Fact]
    public void A_Training_Fight_Casts_The_Defensives_And_Needs_Less_External_Healing()
    {
        var slice = Path.Combine(TestPaths.RepositoryRoot, "data", "fights", "7Zmfx9gq6HjvThzc_fight2_p3.raw.json");
        if (!File.Exists(slice))
        {
            output.WriteLine("No 7Zmfx9gq6HjvThzc_fight2_p3 slice in data/fights.");
            return;
        }
        using var doc = JsonDocument.Parse(File.ReadAllBytes(slice));
        var combatant = doc.RootElement.GetProperty("events").EnumerateArray()
            .First(e => e.GetProperty("type").ValueEquals("combatantinfo") && e.GetProperty("sourceID").GetInt32() == 3);
        var build = CharacterReader.FromCombatantInfo(System.Text.Json.Nodes.JsonNode.Parse(combatant.GetRawText())!.AsObject(), "Meiko", "Meiko");
        var actions = DefaultActionLists.Read("Meiko", DefaultActionLists.DefaultName)!;
        string[] defensiveLines = ["actions+=/twin_souls_bulwark", "actions+=/stone_shield", "actions+=/serenity,if=!legendary"];
        var without = string.Join('\n', actions.Split('\n').Where(l => !defensiveLines.Any(d => l.TrimStart().StartsWith(d))));

        ExternalHealing Run(string list)
        {
            var casts = new ConcurrentDictionary<int, int>();
            var simulator = new MonteCarloSimulator(() =>
            {
                var hero = HeroImporter.Import(build);
                hero.OnCastCompleted += (ability, _, _) => casts.AddOrUpdate(ability.Id, 1, (_, n) => n + 1);
                return hero;
            }, AplParser.ParseScript(list));
            var fight = new FightOptions { IncomingDamage = true };
            var result = simulator.Run(SimTime.FromSeconds(300), Fights, 1, FightSeeds.Of(1), Threads, fight: fight);
            return new(result.MeanExternalHealingRequired!.Value, Defensives.ToDictionary(d => d.Id, d => casts.GetValueOrDefault(d.Id) / (double)result.Iterations));
        }

        var with = Run(actions);
        var bare = Run(without);
        output.WriteLine($"External healing required {with.External:F1} with the defensives, {bare.External:F1} without");
        foreach (var (id, name) in Defensives) output.WriteLine($"  {name,-22} casts a fight {with.Casts[id],6:F2}  without {bare.Casts[id],6:F2}");
        Assert.All(Defensives, d => Assert.True(with.Casts[d.Id] > 0, $"{d.Name} is never cast"));
        Assert.True(with.External < bare.External);
    }
}
