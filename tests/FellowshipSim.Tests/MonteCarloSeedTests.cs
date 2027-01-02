using FellowshipSim.Core.APL;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Import;

namespace FellowshipSim.Tests;

public class MonteCarloSeedTests
{
    [Theory]
    [InlineData("Rime", 120, 3, new[] { 3110588.8190665171, 2912915.3654703498, 3127502.5473174262, 2927662.1764875571 })]
    [InlineData("Ardeos", 120, 3, new[] { 3023286.5953653199, 3148521.0200916748, 2880335.6597108617, 2717885.3947221483 })]
    [InlineData("Gunde", 120, 3, new[] { 4743956.7843101379, 4536916.0943093579, 4843457.3712517377, 4760788.049894589 })]
    [InlineData("Mara", 120, 3, new[] { 2830692.638812968, 2701528.1197992242, 2662324.4298202647, 2895943.3692313661 })]
    [InlineData("Tariq", 120, 3, new[] { 1901412.1393712363, 1964656.5066690298, 2257891.6786568686, 1887600.9932664894 })]
    public void Each_Seed_Gives_Its_Pinned_Totals(string hero, int seconds, int targets, double[] totals)
    {
        var build = System.Text.Json.JsonSerializer.Deserialize<CharacterBuild>(
            File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", $"{hero.ToLowerInvariant()}_character.json")))!;
        var result = new MonteCarloSimulator(build, AplParser.ParseScript(DefaultActionLists.Read(hero, DefaultActionLists.DefaultName)!))
            .Run(SimTime.FromSeconds(seconds), totals.Length, targets, seeds: FightSeeds.Of(1), degreeOfParallelism: 1, keepFightDamage: true);
        Assert.Equal(totals, result.IterationDamage);
    }
}
