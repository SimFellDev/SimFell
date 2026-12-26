using FellowshipSim.Core.APL;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Heroes.Tariq.Abilities;
using FellowshipSim.Core.Import;
using Xunit.Abstractions;

namespace FellowshipSim.Tests;

public class AbilityGroupTests(ITestOutputHelper output)
{
    [Fact]
    public void Thunder_Call_Hits_Are_Part_Of_Their_Ability()
    {
        var build = new CharacterBuild { Hero = "Tariq", PrimaryStat = 1000, CritRating = 400 };
        var result = new MonteCarloSimulator(build, AplParser.ParseScript(DefaultActionLists.Read("Tariq", DefaultActionLists.DefaultName)!))
            .Run(SimTime.FromSeconds(120), 20, 3, degreeOfParallelism: 2, seeds: FightSeeds.Of(1));
        foreach (var ability in result.Abilities) output.WriteLine($"{ability.Name} ({ability.Group ?? "-"}): {ability.Damage:N0}, {ability.Casts:N1} casts");

        var lightning = result.Abilities.Single(a => a.Name == HammerStorm.LightningName);
        Assert.Equal(HammerStorm.AbilityName, lightning.Group);
        Assert.Contains(result.Abilities, a => a.Name == HammerStorm.AbilityName && a.Group == null && a.Casts > 0);
        Assert.All(result.Abilities.Where(a => a.Group != null), a => Assert.Contains(result.Abilities, p => p.Name == a.Group));
    }
}
