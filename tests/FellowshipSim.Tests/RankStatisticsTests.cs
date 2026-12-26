using System.Text.Json;
using FellowshipSim.Core.Customization;
using FellowshipSim.Core.Import;
using FellowshipSim.Engine;
using FellowshipSim.Engine.Ranking;
using Xunit.Abstractions;

namespace FellowshipSim.Tests;

public class RankStatisticsTests(ITestOutputHelper output)
{
    private const double Worn = 1000;

    public enum Shape { Normal, Gamma, Exponential }

    private static double Exponential(Random random) => -Math.Log(1 - random.NextDouble()) - 1;

    private static double Unit(Random random, Shape shape) => shape switch
    {
        Shape.Normal => Math.Sqrt(-2 * Math.Log(1 - random.NextDouble())) * Math.Cos(2 * Math.PI * random.NextDouble()),
        Shape.Gamma => (Exponential(random) + Exponential(random) + Exponential(random) + Exponential(random)) / 2,
        _ => Exponential(random),
    };

    private static RankRun Finished(int seed, double[] means, double deviation, Shape shape, IReadOnlyList<RankStage> stages)
    {
        var run = new RankRun(new RankRequest(new SimcProfile(new CharacterBuild { Hero = "Rime" }, ""), new SimSettings(10, 60),
            [.. Enumerable.Range(1, means.Length - 1).Select(i => new RankCandidate(i, new BuildChange()))], new RankOptions(stages, new(RankMeasure.Dps), FullResults: 0)));
        var random = new Random(seed);
        while (!run.StagesDone)
        {
            while (run.Take(1) is { Count: > 0 } batch)
            {
                run.Add([.. batch.Select(w => new RankWorkResult(w.Index, w.FirstChunk, [.. Enumerable.Range(0, w.Chunks).Select(_ =>
                {
                    var fights = new double[RankSims.ChunkFights];
                    for (var i = 0; i < fights.Length; i++) fights[i] = means[w.Index] + deviation * Unit(random, shape);
                    return new RankChunk(fights);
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
    [InlineData(Shape.Normal, 1, 1.0)]
    [InlineData(Shape.Normal, 20, 20.0)]
    [InlineData(Shape.Gamma, 20, 20.0)]
    [InlineData(Shape.Exponential, 20, 200.0)]
    public async Task The_Margins_Of_A_Gain_And_Of_The_Difference_From_The_Best_Have_The_True_One_In_95_Of_100(Shape shape, int candidates, double deviation)
    {
        var means = Enumerable.Range(0, candidates + 1).Select(i => Worn + (i == 0 ? 0 : i * 2.0)).ToArray();
        var rankings = 6000 / (deviation > 100 ? 10 : 1);
        var (gains, bests, rows) = (0, 0, 0);
        for (var ranking = 0; ranking < rankings; ranking++)
        {
            var result = await ResultOf(Finished(ranking, means, deviation, shape, [new RankStage(0.5, RankPrecisions.MostFights, int.MaxValue)]));
            var best = result.Rows[0];
            foreach (var row in result.Rows)
            {
                rows++;
                if (Math.Abs(row.Mean - result.Base.Mean - (means[row.CandidateId!.Value] - Worn)) <= row.GainMargin) gains++;
                if (row == best || Math.Abs(row.Mean - best.Mean - (means[row.CandidateId.Value] - means[best.CandidateId!.Value])) <= row.BestMargin) bests++;
                Assert.True(row.GainMargin <= 0.51 * Worn / 100, $"{row}");
            }
        }
        output.WriteLine($"{shape}, {candidates} candidates, deviation {deviation / Worn:P1}: gain {(double)gains / rows:P2}, best {(double)bests / rows:P2} of {rows}");
        Assert.InRange((double)gains / rows, 0.935, 0.97);
        Assert.InRange((double)bests / rows, 0.935, 1);
    }

    [Theory]
    [InlineData(Shape.Normal, 5, 20.0)]
    [InlineData(Shape.Normal, 60, 20.0)]
    [InlineData(Shape.Exponential, 5, 40.0)]
    [InlineData(Shape.Exponential, 60, 20.0)]
    [InlineData(Shape.Exponential, 60, 60.0)]
    public async Task The_Best_Candidate_Is_Dropped_As_Clearly_Behind_In_At_Most_1_Of_100_Rankings(Shape shape, int candidates, double deviation)
    {
        const int rankings = 5000;
        var means = Enumerable.Repeat(Worn, candidates + 1).ToArray();
        means[1] += 0.001;
        IReadOnlyList<RankStage> stages = [new(2, RankPrecisions.MostFights, int.MaxValue), new(1, RankPrecisions.MostFights, int.MaxValue), new(0.8, RankPrecisions.MostFights, int.MaxValue), new(0.8, RankPrecisions.MostFights, int.MaxValue)];
        var dropped = 0;
        for (var ranking = 0; ranking < rankings; ranking++)
        {
            var result = await ResultOf(Finished(ranking, means, deviation, shape, stages));
            if (result.Rows.Single(r => r.CandidateId == 1).LastStage < stages.Count) dropped++;
        }
        output.WriteLine($"{shape}, {candidates} candidates, deviation {deviation / Worn:P1}: the best dropped in {dropped} of {rankings} rankings");
        Assert.InRange(dropped, 0, rankings / 100);
    }
}
