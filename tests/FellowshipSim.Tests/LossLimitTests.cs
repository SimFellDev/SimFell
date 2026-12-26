using System.Text.Json;
using FellowshipSim.Core.Customization;
using FellowshipSim.Core.Import;
using FellowshipSim.Engine;
using FellowshipSim.Engine.Ranking;
using Xunit.Abstractions;

namespace FellowshipSim.Tests;

public class LossLimitTests(ITestOutputHelper output)
{
    private const double WornDps = 1000, WornSurvival = 2000, DamageTaken = 5000;

    private readonly record struct Means(double DpsGain, double SurvivalGain)
    {
        public double Dps => WornDps * (1 + DpsGain / 100);

        public double SurvivalOf(RankMeasure measure) => WornSurvival * (1 + SurvivalGain / 100 * (measure == RankMeasure.Ehrps ? -1 : 1));
    }

    private static RankFocus Balance(RankMeasure survival) => new(RankMeasure.Balance, survival);

    private static RankRow Worn => new(null, 100, 0.1, 1000, 1, Dps: new(WornDps, 1), Survival: new(WornSurvival, 2));

    private static RankRow Row(RankMeasure survival, double dpsGain, double survivalGain, double marginPercent, int id = 1, double mean = 105)
    {
        var means = new Means(dpsGain, survivalGain);
        return new RankRow(id, mean, 0.1, 1000, 1, Dps: new(means.Dps, 1, WornDps * marginPercent / 100), Survival: new(means.SurvivalOf(survival), 2, WornSurvival * marginPercent / 100));
    }

    private static double Normal(Random random) => Math.Sqrt(-2 * Math.Log(1 - random.NextDouble())) * Math.Cos(2 * Math.PI * random.NextDouble());

    private static RankRun Finished(RankMeasure survival, double? limit, double deviation, int seed, IReadOnlyList<RankStage> stages, params Means[] candidates)
    {
        var focus = Balance(survival);
        var run = new RankRun(new RankRequest(new SimcProfile(new CharacterBuild { Hero = survival == RankMeasure.Ehrps ? "Helena" : "Sylvie" }, ""), new SimSettings(10, 60),
            [.. candidates.Select((_, i) => new RankCandidate(i + 1, new BuildChange()))], new RankOptions(stages, focus, FullResults: 0, LossLimit.Of(limit))));
        IReadOnlyList<Means> means = [default, .. candidates];
        var random = new Random(seed);
        while (!run.StagesDone)
        {
            while (run.Take(1) is { Count: > 0 } batch)
            {
                run.Add([.. batch.Select(w => new RankWorkResult(w.Index, w.FirstChunk, [.. Enumerable.Range(0, w.Chunks).Select(_ =>
                {
                    var (dps, survivals) = (new double[RankSims.ChunkFights], new float[RankSims.ChunkFights]);
                    for (var i = 0; i < dps.Length; i++)
                    {
                        dps[i] = means[w.Index].Dps + WornDps * deviation * Normal(random);
                        survivals[i] = (float)(means[w.Index].SurvivalOf(survival) + WornSurvival * deviation * Normal(random));
                    }
                    return new RankChunk(dps, survivals, DamageTaken * 100, DamageTaken * 100, 100);
                })]))]);
            }
            run.EndStage();
        }
        return run;
    }

    private static readonly SimResult Full = JsonSerializer.Deserialize<SimResult>(
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "main_sim_result.json")), JsonSerializerOptions.Web)!;

    private static Task<RankResult> ResultOf(RankRun run) => run.FinishAsync((_, _, _) => Task.FromResult(Full), null);

    [Theory]
    [InlineData(5.0, 0.0, -4.9, false)]
    [InlineData(5.0, 0.0, -5.0, false)]
    [InlineData(5.0, 0.0, -5.1, false)]
    [InlineData(5.0, 0.0, -5.3, true)]
    [InlineData(5.0, -5.3, 20.0, true)]
    [InlineData(5.0, -5.1, 20.0, false)]
    [InlineData(0.0, 0.0, -0.1, false)]
    [InlineData(0.0, 0.0, -0.3, true)]
    [InlineData(0.0, 3.0, 0.0, false)]
    [InlineData(99.0, 0.0, -98.0, false)]
    public void A_Row_Is_Over_When_Its_Loss_Is_Above_The_Limit_By_More_Than_Its_Margin(double limit, double dpsGain, double survivalGain, bool over)
    {
        foreach (var survival in new[] { RankMeasure.Hps, RankMeasure.Ehrps })
        {
            var gain = new LossLimit(limit).OverOf(Balance(survival), Row(survival, dpsGain, survivalGain, marginPercent: 0.2), Worn);
            Assert.Equal(over, gain != null);
            if (gain is { } side) Assert.Equal(dpsGain < 0 ? RankMeasure.Dps : survival, side.Measure);
        }
    }

    [Fact]
    public void A_Row_Over_On_Both_Sides_Names_The_Side_Furthest_Over()
    {
        Assert.Equal(RankMeasure.Dps, new LossLimit(5).OverOf(Balance(RankMeasure.Hps), Row(RankMeasure.Hps, -12, -8, 0.2), Worn)!.Value.Measure);
        Assert.Equal(RankMeasure.Ehrps, new LossLimit(5).OverOf(Balance(RankMeasure.Ehrps), Row(RankMeasure.Ehrps, -6, -8, 0.2), Worn)!.Value.Measure);
    }

    [Theory]
    [InlineData(RankMeasure.Hps)]
    [InlineData(RankMeasure.Ehrps)]
    public async Task Rows_Over_The_Limit_Are_After_The_Others_In_The_Same_Order(RankMeasure survival)
    {
        IReadOnlyList<RankStage> stages = [new RankStage(0, 1000, int.MaxValue)];
        Means[] means = [new(30, -8), new(5, 1), new(2, 2), new(40, -6), new(10, -4)];
        var limited = await ResultOf(Finished(survival, 5, 0.01, 1, stages, means));
        var unlimited = await ResultOf(Finished(survival, null, 0.01, 1, stages, means));
        int?[] order = [.. unlimited.Rows.Select(r => r.CandidateId)];
        Assert.Equal(4, order[0]);
        Assert.Equal([.. order.Except([1, 4]), .. order.Intersect([1, 4])], limited.Rows.Select(r => r.CandidateId));
        Assert.Null(limited.Rows[0].BestMargin);
        Assert.Equal(unlimited.Rows.Select(r => r.Mean), limited.Rows.OrderByDescending(r => r.Mean).Select(r => r.Mean));
    }

    [Theory]
    [InlineData(RankMeasure.Hps)]
    [InlineData(RankMeasure.Ehrps)]
    public async Task A_Candidate_Over_Or_In_Doubt_Removes_No_Other_And_One_Clearly_Over_Leaves(RankMeasure survival)
    {
        IReadOnlyList<RankStage> stages = [new RankStage(0, 1000, int.MaxValue), new RankStage(0, 4000, int.MaxValue)];
        Means[] means = [new(30, -8), new(40, -5.02), new(3, 1), new(2.9, 1)];
        int?[] StageOneOf(RankResult result) => [.. result.Rows.Where(r => r.LastStage == 1).Select(r => r.CandidateId).Order()];
        Assert.Equal([1], StageOneOf(await ResultOf(Finished(survival, 5, 0.03, 1, stages, means))));
        Assert.Contains(3, StageOneOf(await ResultOf(Finished(survival, null, 0.03, 1, stages, means))));

        Means[] withALeader = [.. means, new(20, -2)];
        Assert.Equal([1, 3, 4], StageOneOf(await ResultOf(Finished(survival, 5, 0.03, 1, stages, withALeader))));
    }

    [Fact]
    public async Task The_Survivor_Cap_Has_Places_For_The_Candidates_Within_The_Limit()
    {
        IReadOnlyList<RankStage> stages = [new RankStage(0, 200, MostSurvivors: 4), new RankStage(0, 4000, int.MaxValue)];
        Means[] means = [.. Enumerable.Range(0, 8).Select(i => new Means(10 + i * 0.1, -5.5)), new(3, -1), new(2.9, -1)];
        var limited = await ResultOf(Finished(RankMeasure.Hps, 5, 0.02, 3, stages, means));
        Assert.Equal(4, limited.Stages[0].Survivors);
        Assert.True(limited.Stages[0].SurvivorLimitReached);
        Assert.All([9, 10], id => Assert.Equal(2, limited.Rows.Single(r => r.CandidateId == id).LastStage));
        Assert.Contains(limited.Rows[0].CandidateId, new int?[] { 9, 10 });
        var unlimited = await ResultOf(Finished(RankMeasure.Hps, null, 0.02, 3, stages, means));
        Assert.All([9, 10], id => Assert.Equal(1, unlimited.Rows.Single(r => r.CandidateId == id).LastStage));
    }

    [Theory]
    [InlineData(RankMeasure.Hps, 5, 0.1)]
    [InlineData(RankMeasure.Hps, 40, 0.1)]
    [InlineData(RankMeasure.Ehrps, 5, 0.1)]
    [InlineData(RankMeasure.Ehrps, 40, 0.1)]
    [InlineData(RankMeasure.Ehrps, 5, 0.3)]
    public async Task The_Best_Candidate_At_The_Limit_Is_Removed_In_At_Most_1_Of_100_Rankings(RankMeasure survival, int others, double deviation)
    {
        const int rankings = 3000;
        IReadOnlyList<RankStage> stages = [new(2, RankPrecisions.MostFights, int.MaxValue), new(1, RankPrecisions.MostFights, int.MaxValue), new(0.8, RankPrecisions.MostFights, int.MaxValue)];
        Means[] means = [new(10.002, -4.999), .. Enumerable.Range(0, others).Select(i => i % 2 == 0 ? new Means(10, -4.999) : new Means(18, -5.001))];
        var (removed, wrongLeader) = (0, 0);
        for (var ranking = 0; ranking < rankings; ranking++)
        {
            var result = await ResultOf(Finished(survival, 5, deviation, ranking, stages, means));
            if (result.Rows.Single(r => r.CandidateId == 1).LastStage < stages.Count) removed++;
            if (result.Rows.Any(r => r.CandidateId % 2 == 0 && r.LastStage < stages.Count)) wrongLeader++;
        }
        output.WriteLine($"{survival}, {others + 1} candidates, deviation {deviation:P0}: the best within the limit removed in {removed} of {rankings} rankings ({(double)removed / rankings:P2}), any other within it in {wrongLeader}");
        Assert.InRange(removed, 0, rankings / 100);
    }

    [Theory]
    [InlineData("Helena")]
    [InlineData("Sylvie")]
    public async Task A_Limited_Ranking_Is_Equal_At_1_And_4_Threads(string hero)
    {
        async Task<string> Result(int threads)
        {
            var request = RankingFixture.Request(hero, candidates: 8, threads: threads);
            var result = await new LocalSimEngine().RankAsync(request with { Options = request.Options with { LossLimit = new LossLimit(1), FullResults = 0 } });
            return JsonSerializer.Serialize(result, SimChunks.Json);
        }
        Assert.Equal(await Result(1), await Result(4));
    }

    [Fact]
    public void A_Limit_Needs_The_Balance_Focus_And_A_Percent_In_Range()
    {
        var request = RankingFixture.Request("Helena", candidates: 1);
        RankRun Run(RankFocus focus, double percent) => new(request with { Options = request.Options with { Focus = focus, LossLimit = new LossLimit(percent) } });
        Assert.NotNull(Run(Balance(RankMeasure.Ehrps), 0));
        foreach (var percent in new[] { -1, 100, double.NaN }) Assert.Throws<SimEngineException>(() => Run(Balance(RankMeasure.Ehrps), percent));
        Assert.Throws<SimEngineException>(() => Run(new(RankMeasure.Dps, RankMeasure.Ehrps), 5));
        Assert.Throws<SimEngineException>(() => Run(new(RankMeasure.Dps), 5));
    }

    [Fact]
    public void A_Drop_Over_The_Limit_Is_No_Gain_Of_A_Dungeon()
    {
        const string dungeon = "Cithrel's Fall";
        var build = RankingFixture.Profile("Sylvie").Build;
        IReadOnlyList<GearItem> items = [.. GearItem.Of("Sylvie").Where(i => !i.Legendary && i.Dungeons.Contains(dungeon) && i.Kind is GearKind.Hands or GearKind.Feet && build.Gear.All(p => p.ItemId != i.Id))
            .GroupBy(i => i.Kind).Select(g => g.First())];
        Assert.Equal(2, items.Count);
        var candidates = DropCandidates.Of(build, DungeonRun.Default, items, null, 2, new Dictionary<Modifier, double>());
        DungeonGain Of(LossLimit? limit, params GearItem[] gaining)
        {
            var rows = candidates.Rows.Select(c => Row(RankMeasure.Hps, 20, c.Item == items[0] ? -8 : 1, 0.2, c.Id, gaining.Contains(c.Item) ? 106 : 90)).ToList();
            return Assert.Single(ExpectedGains.Of(build, DungeonRun.Default, [dungeon], candidates, new RankResult(Worn, rows, [], []), Balance(RankMeasure.Hps), limit));
        }
        var (unlimited, limited) = (Of(null, [.. items]), Of(new LossLimit(5), [.. items]));
        Assert.Equal(Of(null, items[1]), limited);
        Assert.InRange(limited.ExpectedGain, 1, unlimited.ExpectedGain - 1);
        Assert.InRange(limited.Chance, 0.1, unlimited.Chance - 0.01);
        Assert.Equal(0, Of(new LossLimit(5), items[0]).ExpectedGain);
    }

    [Fact]
    public void The_Limit_Left_Counts_The_Gains_And_Losses_Before_It()
    {
        RankRow After(double dpsGain, double survivalGain, RankMeasure survival) => Row(survival, dpsGain, survivalGain, 0.2);
        var healer = new LossLimit(5).After(Worn, After(10, -3, RankMeasure.Hps));
        Assert.Equal(100 - 95 / 1.1, healer.PercentLeftOf(RankMeasure.Dps), 6);
        Assert.Equal(100 - 95 / 0.97, healer.PercentLeftOf(RankMeasure.Hps), 6);
        var tank = new LossLimit(5).After(Worn, After(-2, -3, RankMeasure.Ehrps));
        Assert.Equal(100 - 95 / 0.98, tank.PercentLeftOf(RankMeasure.Dps), 6);
        Assert.Equal(100 * (1.05 / 1.03 - 1), tank.PercentLeftOf(RankMeasure.Ehrps), 6);
        Assert.Equal(5, new LossLimit(5).PercentLeftOf(RankMeasure.Ehrps));
        Assert.Equal(0, new LossLimit(0).PercentLeftOf(RankMeasure.Dps));
    }

    [Theory]
    [InlineData(1.0)]
    [InlineData(3.0)]
    public async Task A_Customization_Runs_Limit_Is_For_The_Whole_Change(double limit)
    {
        var profile = RankingFixture.Profile("Sylvie");
        double Crit(CharacterBuild build) => build.GearTotals().Crit + build.SocketedGemIds.Sum();
        var start = Crit(CustomizationRun.StartOf(profile.Build, CustomizationOptions.Every));
        SideValues Sides(CharacterBuild build) => new(WornDps + 4 * (Crit(build) - start), WornSurvival - 1.7 * (Crit(build) - start));
        var engine = new RankingEngine { SidesOf = Sides, ScoreOf = b => 50 * Sides(b).Dps / WornDps + 50 * Sides(b).Survival / WornSurvival };
        Task<CustomizationResult> Run(double? percent) => CustomizationRun.RunAsync(engine, profile, new SimSettings(2, 10, DegreeOfParallelism: 2, Seed: 1),
            new CustomizationOptions(new HashSet<CustomizationKind> { CustomizationKind.Gems }) { MostRounds = 8 }, focus: Balance(RankMeasure.Hps), lossLimit: percent);

        var unlimited = await Run(null);
        engine.Requests.Clear();
        var limited = await Run(limit);
        double LossOf(CharacterBuild build) => 100 * (1 - Sides(build).Survival / WornSurvival);
        output.WriteLine($"limit {limit}%: {limited.Steps.Steps.Count} steps to {LossOf(limited.Best):F2}%, without it {unlimited.Steps.Steps.Count} to {LossOf(unlimited.Best):F2}%");
        Assert.True(LossOf(unlimited.Best) > limit);
        Assert.InRange(LossOf(limited.Best), 0, limit + 0.02);
        Assert.True(limited.Steps.StoppedByTheLossLimit);
        Assert.False(unlimited.Steps.StoppedByTheLossLimit);
        var rounds = engine.Requests.Where(r => r.Candidates.Count > 1).ToList();
        Assert.Equal(limited.Steps.Rounds, rounds.Count);
        Assert.All(rounds, r => Assert.Equal(100 * (1 - (1 - limit / 100) * WornSurvival / Sides(r.Base.Build).Survival), r.Options.LossLimit!.PercentLeftOf(RankMeasure.Hps), 6));
        Assert.Equal(limit, engine.Requests[^1].Options.LossLimit!.PercentLeftOf(RankMeasure.Hps));
        Assert.Equal(limit, limited.ToSaved().LossLimit);
        Assert.DoesNotContain("lossLimit", JsonSerializer.Serialize(unlimited.ToSaved(), JsonSerializerOptions.Web), StringComparison.OrdinalIgnoreCase);
    }
}
