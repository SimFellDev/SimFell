using FellowshipSim.Core.Customization;
using FellowshipSim.Core.Import;

namespace FellowshipSim.Engine.Ranking;

public static class StatScreen
{
    public const int FightsPerCandidate = RankSims.ChunkFights;

    internal const double ErrorsApart = 4;

    private const int SampleShare = 4;

    private const int SampledPerCheck = 2;

    private const int SampleSeedOffset = 1_000_000;

    private sealed record Screening(ISimEngine Engine, SimcProfile Worn, SimSettings Settings, RankOptions Options, BagRequest Bag,
        IReadOnlyDictionary<Modifier, double> Values, IProgress<RankProgress>? Progress);

    public static async Task<ScreenedCandidates> RunAsync(ISimEngine engine, SimcProfile worn, SimSettings settings, RankOptions options, BagRequest bag,
        IReadOnlyDictionary<Modifier, double> values, IProgress<RankProgress>? progress = null, CancellationToken ct = default)
    {
        var screening = new Screening(engine, worn, settings with { FirstSeed = settings.FirstSeed + SampleSeedOffset, Iterations = 1, TargetError = 0 }, options, bag, values, progress);
        var fightsOfStageOne = ExpectedFights.OfCandidate(options.Stages[0], MeasuredFights.Of(worn.Build.Hero, options.Measure));
        var fights = bag.CandidateLimit * fightsOfStageOne;
        var used = 0L;

        var sample = await engine.SampleBagAsync(new SampleRequest(bag, (int)Math.Min(int.MaxValue, Math.Max(1, fights / SampleShare / FightsPerCandidate))), ct);
        var mostChecks = sample.Count / SampledPerCheck;
        var mostSimmed = sample.Count + mostChecks;
        var rows = await SimAsync(screening, sample, 0, mostSimmed, ct);
        used += (long)rows.Count * FightsPerCandidate;
        var picks = await engine.PickBagAsync(new PickRequest(bag, options.Measure, rows, Room()), ct);

        var sampled = sample.Select(c => c.Choices).ToHashSet();
        var checks = picks.Picks.Where(p => !sampled.Contains(p.Candidate.Choices)).Take(mostChecks).ToList();
        var checkRows = checks.Count == 0 ? [] : await SimAsync(screening, [.. checks.Select(c => c.Candidate)], rows.Count, mostSimmed, ct);
        used += (long)checkRows.Count * FightsPerCandidate;
        var disagreement = checks.Count == 0 ? 0 : DisagreementOf(checks, checkRows);
        var secondFit = disagreement > picks.Error;
        if (secondFit) picks = await engine.PickBagAsync(new PickRequest(bag, options.Measure, [.. rows, .. checkRows], Room(), disagreement), ct);

        var picked = picks.Picks.Take(Room()).Select(p => p.Candidate).ToList();
        return new ScreenedCandidates(picked, new ScreenCounts(rows.Count, checkRows.Count, secondFit, picks.Reaching, picked.Count,
            picks.Error / Math.Abs(picks.Picks[0].Fit) * Core.Domain.Percentage.PerFraction));

        int Room() => (int)Math.Max(1, (fights - used) / fightsOfStageOne);
    }

    private static async Task<IReadOnlyList<ScreenRow>> SimAsync(Screening screening, IReadOnlyList<BagCandidate> candidates, int candidatesBefore,
        int candidatesExpected, CancellationToken ct)
    {
        var (engine, worn, settings, options, bag, values, progress) = screening;
        var changes = (await BagChanges.OfAsync(candidates, bag.Selection, worn.Build, values, ct)).Select((c, i) => new RankCandidate(i, c)).ToList();
        var stage = new RankStage(TargetError: 0, MostFights: FightsPerCandidate, MostSurvivors: int.MaxValue);
        var result = await engine.RankAsync(new RankRequest(worn, settings, changes,
            options with { Stages = [stage], FullResults = 0 }), progress == null ? null : new ScreenProgress((long)candidatesBefore * FightsPerCandidate, (long)candidatesExpected * FightsPerCandidate, progress), ct);
        return [.. result.Rows.OrderBy(r => r.CandidateId).Select(r => new ScreenRow(candidates[r.CandidateId!.Value], r.Mean, r.Margin))];
    }

    private static double DisagreementOf(IReadOnlyList<ScreenPick> picks, IReadOnlyList<ScreenRow> rows)
    {
        var square = picks.Zip(rows, (pick, row) => (row.Mean - pick.Fit) * (row.Mean - pick.Fit)).Average();
        return Math.Sqrt(Math.Max(0, square - StatFit.NoiseOf(rows.Select(r => r.Margin))));
    }
}
