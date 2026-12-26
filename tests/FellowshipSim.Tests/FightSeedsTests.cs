using System.Text.Json;
using FellowshipSim.Core.Engine;
using FellowshipSim.Engine;
using FellowshipSim.Engine.Ranking;

namespace FellowshipSim.Tests;

public class FightSeedsTests
{
    private static readonly RunSeed Uuid = RunSeed.Parse("0f8fad5b-d9cb-469f-a165-70867728950e")!.Value;

    private static string Json<T>(T value) => JsonSerializer.Serialize(value, SimChunks.Json);

    [Fact]
    public void No_Two_Fights_Of_A_Run_Share_A_Seed()
    {
        foreach (var run in new[] { Uuid, 0, 1, -1, int.MaxValue, RunSeed.New() })
        {
            var seeds = new HashSet<FightSeed>();
            var parties = new HashSet<FightSeed>();
            var numbers = new HashSet<ulong>();
            var fights = 0;
            foreach (var part in Enum.GetValues<RunPart>())
            {
                foreach (var round in new[] { 0, 1, 2, 300 })
                {
                    foreach (var build in new[] { 0, 1, 2, 100_000 })
                    {
                        for (var fight = 0; fight < 200; fight++, fights++)
                        {
                            var seed = new FightSeeds(run, part, round, build)[fight];
                            seeds.Add(seed);
                            parties.Add(seed.ForParty());
                            numbers.Add(BitConverter.DoubleToUInt64Bits(new SimulationRng(seed).NextDouble()));
                        }
                    }
                }
            }
            Assert.Equal(fights, seeds.Count);
            Assert.Equal(fights, parties.Count);
            Assert.Empty(seeds.Intersect(parties));
            Assert.Equal(fights, numbers.Count);
        }
    }

    [Fact]
    public void Close_Manual_Seeds_And_New_Runs_Share_No_Fight()
    {
        var runs = Enumerable.Range(-20, 40).Select(n => (RunSeed)n).Concat(Enumerable.Range(0, 40).Select(_ => RunSeed.New())).ToList();
        Assert.Equal(runs.Count * 500, runs.SelectMany(r => Enumerable.Range(0, 500).Select(f => FightSeeds.Of(r)[f])).Distinct().Count());
    }

    [Fact]
    public void The_First_Rolls_Of_Fights_Next_To_Each_Other_Are_Independent()
    {
        const int fights = 100_000;
        double[] Rolls(FightSeeds seeds) => [.. Enumerable.Range(0, fights).Select(f => new SimulationRng(seeds[f]).NextDouble() - 0.5)];
        var worn = Rolls(FightSeeds.Of(1));
        var next = Rolls(FightSeeds.Of(1) with { FirstFight = 1 });
        var candidate = Rolls(FightSeeds.Of(1) with { Build = 1 });
        double Correlation(double[] first, double[] second) => first.Zip(second, (a, b) => a * b).Average() * 12;
        Assert.InRange(worn.Average(), -0.004, 0.004);
        Assert.Equal(1, Correlation(worn, worn), 0.02);
        Assert.InRange(Correlation(worn, next), -0.015, 0.015);
        Assert.InRange(Correlation(worn, candidate), -0.015, 0.015);
    }

    [Theory]
    [InlineData("7", true)]
    [InlineData("-7", true)]
    [InlineData("0f8fad5b-d9cb-469f-a165-70867728950e", true)]
    [InlineData("1.5", false)]
    [InlineData("99999999999", false)]
    [InlineData("frost", false)]
    [InlineData("", false)]
    public void A_Seed_Is_A_Whole_Number_Or_A_Uuid(string text, bool valid)
    {
        Assert.Equal(valid ? text : null, RunSeed.Parse(text)?.ToString());
        if (RunSeed.Parse(text) is { } seed) Assert.Equal(seed, JsonSerializer.Deserialize<RunSeed>(Json(seed), SimChunks.Json));
    }

    [Fact]
    public void Settings_Keep_Their_Seeds_In_Json_And_Old_Settings_Have_None()
    {
        var settings = new SimSettings(5, 60, Seed: Uuid).SeededFor(RunPart.Sample, round: 2, build: 3);
        var read = JsonSerializer.Deserialize<SimSettings>(Json(settings), SimChunks.Json)!;
        Assert.Equal(settings, read);
        Assert.Equal(settings.Seeds!.Value[4], read.Seeds!.Value[4]);
        var old = JsonSerializer.Deserialize<SimSettings>("""{"iterations":5,"durationSeconds":60,"targetCount":1,"firstSeed":1}""", SimChunks.Json)!;
        Assert.Null(old.Seed);
        Assert.Null(old.Seeds);
        Assert.NotEqual(old.Seeded().Seeds, old.Seeded().Seeds);
    }
}
