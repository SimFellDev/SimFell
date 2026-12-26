using System.Text.Json;
using FellowshipSim.Core.Customization;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Import;
using FellowshipSim.Engine;
using FellowshipSim.Engine.Ranking;
using FellowshipSim.UI.Debugger;

namespace FellowshipSim.Tests;

public class UniqueSeedsTests
{
    private static readonly SimSettings Settings = new(20, 20, DegreeOfParallelism: 4);

    private static readonly RankOptions Options = new([new(5, 100, 6), new(2, 200, int.MaxValue)], new(RankMeasure.Dps), FullResults: 2);

    private readonly LocalSimEngine _engine = new();

    private readonly RankingEngine _ranking = new() { Fights = [] };

    private static string Json<T>(T value) => JsonSerializer.Serialize(value, SimChunks.Json);

    private void AssertEachFightHasItsOwnSeed(RunSeed? run, params RunPart[] parts)
    {
        var shared = _ranking.Fights!.GroupBy(f => f.Seed).Where(g => g.Count() > 1).Select(g => string.Join(" | ", g)).ToList();
        Assert.True(shared.Count == 0, shared.FirstOrDefault());
        Assert.Equal(parts.Order(), _ranking.Fights.Select(f => f.Seeds.Part).Distinct().Order());
        var simmed = Assert.Single(_ranking.Fights.Select(f => f.Seeds.Run).Distinct());
        if (run != null) Assert.Equal(run, simmed);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(1)]
    public async Task No_Two_Fights_Of_A_Droptimizer_Run_Share_A_Seed(int? seed)
    {
        var settings = Settings with { Seed = seed };
        var result = await DroptimizerRun.RunAsync(_ranking, RankingFixture.Profile("Rime"), settings, DungeonRun.Default, [.. GearItem.DungeonsOf("Rime").Take(2)], Options);
        AssertEachFightHasItsOwnSeed(result.Settings.Seeds!.Value.Run, RunPart.Candidates, RunPart.ModifierValues, RunPart.FullResults);
        if (seed != null) Assert.Equal(seed.Value, result.Settings.Seeds.Value.Run);
        Assert.Equal(result.Settings.Seeds, result.ToSaved().Settings.Seeds);
    }

    [Fact]
    public async Task No_Two_Fights_Of_A_Customization_Run_Share_A_Seed_Over_Its_Rounds()
    {
        var customizations = new CustomizationOptions(new HashSet<CustomizationKind> { CustomizationKind.Aspects }) with { MostRounds = 3 };
        await CustomizationRun.RunAsync(_ranking, RankingFixture.Profile("Rime"), Settings, customizations, Options);
        AssertEachFightHasItsOwnSeed(null, RunPart.Candidates, RunPart.ModifierValues, RunPart.WholeGain, RunPart.FullResults);
        Assert.True(_ranking.Fights!.Select(f => f.Seeds.Round).Distinct().Count() > 1);
    }

    [Fact]
    public async Task No_Two_Fights_Of_A_Screened_Bag_Share_A_Seed()
    {
        var profile = RankingFixture.Profile("Rime");
        foreach (var kind in GearItem.Of("Rime").GroupBy(i => i.Kind))
        {
            var item = kind.First(i => !i.Legendary && profile.Build.Gear.All(p => p.ItemId != i.Id));
            profile.Build.AddToBag(new BagItem(item.Id, item.MaxTempers));
        }
        var result = await BestInBagRun.RunAsync(_ranking, profile, Settings, BagPicks.Every, 200, Options);
        Assert.NotNull(result.Counts.Screen);
        AssertEachFightHasItsOwnSeed(null,
            [RunPart.Candidates, RunPart.ModifierValues, RunPart.Sample, RunPart.FullResults, .. result.Counts.Screen.Checked > 0 ? [RunPart.SampleChecks] : Array.Empty<RunPart>()]);
    }

    [Fact]
    public void A_Rankings_Chunk_Has_The_Fights_Of_Its_Candidates_Seeds_And_Both_Measures()
    {
        var request = RankingFixture.Request("Helena", candidates: 2);
        var settings = request.Settings.SeededFor(RunPart.Candidates, round: 3);
        var chunk = new RankSims(request.Base, settings, request.Options).Run([new RankWork(2, request.Candidates[1], 1, 4, 1)])[0].Chunks[0];
        var profile = RankSims.ProfileOf(request.Base, request.Candidates[1]);
        var expected = SimChunks.NewSimulator(profile).RunMeasures(4 * RankSims.ChunkFights, RankSims.ChunkFights, SimTime.FromSeconds(settings.DurationSeconds),
            new FightSeeds(1, RunPart.Candidates, Round: 3, Build: 2), fight: settings.FightFor(profile));
        Assert.Equal(expected.Dps, chunk.Dps);
        Assert.Equal(expected.Ehrps!.Select(v => (float)v), chunk.Survival!);
    }

    [Fact]
    public async Task Two_Runs_With_No_Seed_Differ_And_A_Results_Seed_Repeats_It_At_1_2_And_4_Threads()
    {
        var profile = RankingFixture.Profile("Rime");
        var first = await _engine.SimulateAsync(profile, Settings with { Iterations = 60 });
        var second = await _engine.SimulateAsync(profile, Settings with { Iterations = 60 });
        Assert.NotEqual(first.MeanDps, second.MeanDps);
        Assert.NotEqual(first.Seeds!.Value.Run, second.Seeds!.Value.Run);
        foreach (var threads in new[] { 1, 2, 4 })
        {
            var again = await _engine.SimulateAsync(profile, Settings with { Iterations = 60, Seed = first.Seeds.Value.Run, DegreeOfParallelism = threads });
            Assert.Equal(Json(first), Json(again));
        }
    }

    [Fact]
    public async Task Two_Rankings_With_No_Seed_Differ_And_A_Manual_Seed_Repeats_One_At_1_2_And_4_Threads()
    {
        var request = RankingFixture.Request("Rime", candidates: 6);
        var unseeded = request with { Settings = request.Settings with { Seed = null } };
        Assert.NotEqual(Json(await _engine.RankAsync(unseeded)), Json(await _engine.RankAsync(unseeded)));
        var expected = Json(await _engine.RankAsync(request with { Settings = request.Settings with { Seed = 9 } }));
        foreach (var threads in new[] { 1, 2, 4 })
        {
            Assert.Equal(expected, Json(await _engine.RankAsync(request with { Settings = request.Settings with { Seed = 9, DegreeOfParallelism = threads } })));
        }
    }

    [Theory]
    [InlineData("Rime")]
    [InlineData("Helena")]
    [InlineData("Sylvie")]
    public async Task A_Sim_In_Chunks_Through_Json_Is_The_Engines_For_One_Uuid(string hero)
    {
        var profile = RankingFixture.Profile(hero);
        var settings = (Settings with { Iterations = 40 }).Seeded();
        SimChunks Worker() => new(JsonSerializer.Deserialize<SimcProfile>(Json(profile), SimChunks.Json)!, JsonSerializer.Deserialize<SimSettings>(Json(settings), SimChunks.Json)!);
        SimChunks[] workers = [Worker(), Worker()];
        var chunks = Enumerable.Range(0, SimChunks.Count(settings)).Select(c => JsonSerializer.Deserialize<MonteCarloChunk>(Json(workers[c % 2].Run(c)), SimChunks.Json)!).ToList();
        Assert.Equal(Json(await _engine.SimulateAsync(profile, settings)), Json(Worker().Combine(chunks)));
    }

    [Fact]
    public async Task The_Debugger_Traces_The_Typical_Fight_Of_A_Run_With_No_Seed()
    {
        var profile = RankingFixture.Profile("Rime");
        var settings = Settings with { LengthVariance = 0.2, Iterations = 40 };
        var result = await _engine.SimulateAsync(profile, settings);
        var state = new AplDebuggerState();
        state.OpenSimFight("Rime", new SimProfile(profile, settings).Format(), settings, result);
        var trace = await _engine.TraceFightAsync(state.SimProfile!, state.SimSettings!);
        Assert.Equal(result.Casts, trace.Casts);
    }
}
