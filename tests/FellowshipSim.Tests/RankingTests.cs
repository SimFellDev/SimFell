using FellowshipSim.Core.Engine;
using System.Text.Json;
using FellowshipSim.Core.Customization;
using FellowshipSim.Core.Import;
using FellowshipSim.Engine;
using FellowshipSim.Engine.Ranking;

namespace FellowshipSim.Tests;

public class RankingTests
{
    private readonly LocalSimEngine _engine = new();

    [Theory]
    [InlineData("Rime", RankMeasure.Dps, null)]
    [InlineData("Helena", RankMeasure.Dps, RankMeasure.Ehrps)]
    [InlineData("Helena", RankMeasure.Ehrps, RankMeasure.Ehrps)]
    [InlineData("Helena", RankMeasure.Balance, RankMeasure.Ehrps)]
    [InlineData("Sylvie", RankMeasure.Dps, RankMeasure.Hps)]
    [InlineData("Sylvie", RankMeasure.Hps, RankMeasure.Hps)]
    [InlineData("Sylvie", RankMeasure.Balance, RankMeasure.Hps)]
    public async Task One_Request_Has_Equal_Results_At_1_And_4_Threads_And_In_Batches_Through_Json(string hero, RankMeasure measure, RankMeasure? survival)
    {
        var request = RankingFixture.Request(hero, candidates: 8, focus: new(measure, survival));
        var one = await _engine.RankAsync(request with { Settings = request.Settings with { DegreeOfParallelism = 1 } });
        var eight = await _engine.RankAsync(request with { Settings = request.Settings with { DegreeOfParallelism = 8 } });
        Assert.Equal(Json(one), Json(eight));

        var sent = Read<RankRequest>(Json(request));
        var workers = Enumerable.Range(0, 3).Select(_ => new RankSims(sent.Base, sent.Settings.Seeded(), sent.Options)).ToList();
        var run = new RankRun(request);
        await run.RunStagesAsync(workers.Count, (worker, batch, _) =>
            Task.Run(() => Read<IReadOnlyList<RankWorkResult>>(Json(workers[worker].Run(Read<List<RankWork>>(Json(batch)))))), null, CancellationToken.None);
        Assert.Equal(Json(one), Json(await run.FinishAsync((profile, settings, progress) => _engine.SimulateAsync(profile, settings, progress), null)));

        Assert.Equal(8, one.Rows.Count);
        Assert.Equal(8, one.Stages[0].Candidates);
        Assert.Equal(3, one.Results.Count);
        Assert.All(one.Rows.Prepend(one.Base), r => Assert.True(r is { Mean: > 0, Margin: > 0, Fights: >= RankPrecisions.LeastFights }));
        Assert.All(one.Rows, r => Assert.True(r.GainMargin > 0));
        Assert.All(one.Rows, r => Assert.Equal(survival != null, r is { Dps: { Mean: > 0, GainMargin: > 0 }, Survival: { Mean: > 0, GainMargin: > 0 } }));
        Assert.Equal(survival == RankMeasure.Ehrps, one.BaseDtps > one.Base.Survival?.Mean);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(200)]
    public async Task Few_And_Many_Candidates_Have_Equal_Rows_At_1_2_And_4_Threads(int candidates)
    {
        var request = RankingFixture.Request("Rime", candidates);
        var one = await _engine.RankAsync(request with { Settings = request.Settings with { DegreeOfParallelism = 1 } });
        foreach (var threads in new[] { 2, 4 })
        {
            Assert.Equal(Json(one), Json(await _engine.RankAsync(request with { Settings = request.Settings with { DegreeOfParallelism = threads } })));
        }
    }

    [Fact]
    public async Task One_Candidate_Has_Every_Worker_At_Once()
    {
        var request = RankingFixture.Request("Rime", candidates: 0) with { Options = new([new RankStage(0, 10_000, 1)], new(RankMeasure.Dps), 0) };
        var sims = new RankSims(request.Base, request.Settings.Seeded(), request.Options);
        var running = 0;
        var every = new TaskCompletionSource();
        await new RankRun(request).RunStagesAsync(8, async (_, batch, stop) =>
        {
            if (Interlocked.Increment(ref running) == 8) every.TrySetResult();
            await every.Task.WaitAsync(TimeSpan.FromSeconds(30), stop);
            return sims.Run(batch, stop);
        }, null, CancellationToken.None);
        Assert.True(every.Task.IsCompletedSuccessfully);
    }

    [Theory]
    [InlineData("Rime", RankMeasure.Dps)]
    [InlineData("Helena", RankMeasure.Ehrps)]
    [InlineData("Sylvie", RankMeasure.Hps)]
    public async Task A_Row_Has_The_Mean_And_Margin_Of_A_Sim_Of_As_Many_Fights_Within_Their_Errors(string hero, RankMeasure measure)
    {
        var request = RankingFixture.Request(hero, candidates: 1, focus: RankFocus.OfSaved(measure, null));
        var row = (await _engine.RankAsync(request with { Options = request.Options with { Stages = [new(0, 2000, 1)] } })).Rows[0];
        Assert.Equal(2000, row.Fights);
        var result = await _engine.SimulateAsync(RankSims.ProfileOf(request.Base, request.Candidates[0]), request.Settings with { Iterations = 2000, Seed = 1_000_000 });
        var (_, mean, margin) = request.Options.Measure switch
        {
            RankMeasure.Dps => new FullSim(1, result.MeanDps, result.Margin),
            RankMeasure.Ehrps => new FullSim(1, result.Dtps!.Ehrps, result.EhrpsMargin),
            _ => new FullSim(1, result.MeanHps!.Value, row.Margin),
        };
        Assert.Equal(mean, row.Mean, 2 * Math.Sqrt(margin * margin + row.Margin * row.Margin));
        Assert.Equal(margin, row.Margin, margin * 0.15);
        Assert.InRange(row.GainMargin!.Value, row.Margin, 1.8 * row.Margin);
    }

    [Fact]
    public async Task A_Full_Result_Is_The_Sims_Own()
    {
        var request = RankingFixture.Request("Rime", candidates: 3);
        var result = await _engine.RankAsync(request);
        Assert.Equal([null, result.Rows[0].CandidateId, result.Rows[1].CandidateId], result.Results.Select(r => r.CandidateId));
        foreach (var (id, full) in result.Results)
        {
            var profile = RankSims.ProfileOf(request.Base, request.Candidates.FirstOrDefault(c => c.Id == id));
            Assert.Equal(new FightSeeds(1, RunPart.FullResults, Build: id ?? 0), full.Seeds);
            Assert.Equal(Json(await _engine.SimulateAsync(profile, request.Settings with { Seeds = full.Seeds })), Json(full));
        }
    }

    [Fact]
    public async Task The_Best_Of_200_Candidates_Simmed_In_Full_Or_A_Tie_Of_It_Is_At_The_Top()
    {
        var profile = RankingFixture.Profile("Rime");
        var random = new Random(3);
        var settings = new SimSettings(300, 30, DegreeOfParallelism: 8, Seed: 1);
        var candidates = Enumerable.Range(1, 200)
            .Select(id => new RankCandidate(id, RankingFixture.Tempers(profile.Build, _ => random.Next(id % 9, 9)))).ToList();
        var ranked = await _engine.RankAsync(new RankRequest(profile, settings, candidates,
            new RankOptions([new(3, 300, 50), new(1, 1500, 10), new(0.5, 3000, int.MaxValue)], new(RankMeasure.Dps), 1)));

        var full = new List<FullSim>();
        foreach (var candidate in candidates)
        {
            var result = await _engine.SimulateAsync(RankSims.ProfileOf(profile, candidate), settings);
            full.Add(new FullSim(candidate.Id, result.MeanDps, result.Margin));
        }
        var best = full.MaxBy(f => f.Mean)!;
        var top = full.Single(f => f.Id == ranked.Rows[0].CandidateId);
        Assert.True(best.Mean - top.Mean <= Math.Sqrt(best.Margin * best.Margin + top.Margin * top.Margin), $"{best} is above {top}");
        Assert.True(full.Average(f => f.Mean) + 3 * top.Margin < top.Mean);
        Assert.Equal(200, ranked.Rows.Count);
    }

    [Fact]
    public async Task A_Refused_Build_Names_Its_Candidate()
    {
        var request = RankingFixture.Request("Rime", candidates: 3);
        var refused = new RankCandidate(77, new BuildChange(Modifiers: [new(new(ModifierKind.Aspect, 31), -100)]));
        var exception = await Assert.ThrowsAsync<SimEngineException>(() => _engine.RankAsync(request with { Candidates = [.. request.Candidates, refused] }));
        Assert.StartsWith("Candidate 77: ", exception.Message);
    }

    [Theory]
    [InlineData(RankMeasure.Ehrps, "EHRPS")]
    [InlineData(RankMeasure.Hps, "HPS")]
    public async Task A_Measure_The_Sim_Has_No_Value_For_Is_Refused(RankMeasure measure, string name)
    {
        var request = RankingFixture.Request("Rime", candidates: 1);
        request = request with { Base = request.Base with { ActionList = "actions+=/frost_bolt\n" }, Options = request.Options with { Focus = new(measure, measure) } };
        var exception = await Assert.ThrowsAsync<SimEngineException>(() => _engine.RankAsync(request));
        Assert.Contains($" {name} ", exception.Message);
    }

    [Fact]
    public async Task Progress_Goes_Through_Each_Stage_And_Ends_With_Every_Fight_Done()
    {
        var progress = new Collected();
        var result = await _engine.RankAsync(RankingFixture.Request("Rime", candidates: 8), progress);
        Assert.Equal(progress.Reports.Select(r => r.Stage).Order(), progress.Reports.Select(r => r.Stage));
        Assert.All(progress.Reports, r => Assert.True(r.Stages == 3 && r.FightsDone <= r.FightsExpected));
        var last = progress.Reports[^1];
        Assert.Equal(new RankProgress(4, 3, 300, 300, last.CandidatesDone, last.Candidates), last);
        Assert.True(last.IsFullResults);
        foreach (var (at, stage) in result.Stages.Index()) Assert.Equal(stage.Fights, progress.Reports.Last(r => r.Stage == at + 1).FightsDone);
    }

    [Fact]
    public async Task A_Cancelled_Ranking_Throws_OperationCanceledException()
    {
        using var cancel = new CancellationTokenSource();
        var request = RankingFixture.Request("Rime", candidates: 2000);
        var progress = new Collected(cancel.Cancel);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => _engine.RankAsync(request, progress, cancel.Token));
        Assert.InRange(progress.Reports.Count, 1, 10);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => _engine.RankAsync(request, ct: cancel.Token));
    }

    [Fact]
    public async Task A_Cancelled_Batch_Of_A_Worker_Is_The_Rankings_Last()
    {
        using var cancel = new CancellationTokenSource();
        var request = RankingFixture.Request("Rime", candidates: 50);
        var sims = new RankSims(request.Base, request.Settings.Seeded(), request.Options);
        var batches = 0;
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => new RankRun(request).RunStagesAsync(1, (_, batch, _) =>
        {
            batches++;
            cancel.Cancel();
            return Task.FromResult(sims.Run(batch));
        }, null, cancel.Token));
        Assert.Equal(1, batches);
    }

    private static string Json<T>(T value) => JsonSerializer.Serialize(value, SimChunks.Json);

    private static T Read<T>(string json) => JsonSerializer.Deserialize<T>(json, SimChunks.Json)!;

    private sealed record FullSim(int Id, double Mean, double Margin);

    private sealed class Collected(Action? onReport = null) : IProgress<RankProgress>
    {
        public List<RankProgress> Reports { get; } = [];

        public void Report(RankProgress value)
        {
            Reports.Add(value);
            onReport?.Invoke();
        }
    }
}
