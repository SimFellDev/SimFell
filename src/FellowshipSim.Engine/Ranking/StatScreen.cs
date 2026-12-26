using FellowshipSim.Core.Customization;
using FellowshipSim.Core.Import;

namespace FellowshipSim.Engine.Ranking;

public static class StatScreen
{
    public const int FightsPerCandidate = 100;

    internal const double ErrorsApart = 4;

    private const int SampleShare = 4;

    private const int MostSampledOfACombination = 50;

    private const int SampledPerCheck = 2;

    private sealed record Screening(ISimEngine Engine, SimcProfile Worn, SimSettings Settings, RankOptions Options, BagRequest Bag,
        IReadOnlyDictionary<Modifier, double> Values, IProgress<RankProgress>? Progress);

    public static async Task<ScreenedCandidates> RunAsync(ISimEngine engine, SimcProfile worn, SimSettings settings, RankOptions options, BagRequest bag,
        IReadOnlyDictionary<Modifier, double> values, IProgress<RankProgress>? progress = null, CancellationToken ct = default)
    {
        var screening = new Screening(engine, worn, settings.Seeded() with { Iterations = 1, TargetError = 0 }, options, bag, values, progress);
        var sample = await engine.SampleBagAsync(new SampleRequest(bag, Math.Max(1, bag.CandidateLimit / SampleShare), MostSampledOfACombination), ct);
        var mostChecks = sample.Count / SampledPerCheck;
        var mostSimmed = sample.Count + mostChecks;
        var rows = await SimAsync(screening, RunPart.Sample, sample, 0, mostSimmed, ct);
        var simmed = rows.Count;
        var picks = await engine.PickBagAsync(RequestOf(rows, 0, null), ct);

        var sampled = sample.Select(c => c.Choices).ToHashSet();
        var checks = picks.Picks.Where(p => !sampled.Contains(p.Candidate.Choices)).Take(mostChecks).ToList();
        var checkRows = checks.Count == 0 ? [] : await SimAsync(screening, RunPart.SampleChecks, [.. checks.Select(c => c.Candidate)], rows.Count, mostSimmed, ct);
        simmed += checkRows.Count;
        var disagreement = checks.Count == 0 ? 0 : DisagreementOf(checks.Select(c => c.Fit), checkRows.Select(r => r.Mean), checkRows.Select(r => r.Margin));
        var sideDisagreements = checks.Count == 0 || options.LossLimit == null ? (SideValues?)null : new SideValues(SideDisagreementOf(RankMeasure.Dps), SideDisagreementOf(options.Focus.Survival!.Value));
        var secondFit = disagreement > picks.Error || sideDisagreements is { } apart && (apart.Dps > picks.SideErrors!.Value.Dps || apart.Survival > picks.SideErrors!.Value.Survival);
        if (secondFit) picks = await engine.PickBagAsync(RequestOf([.. rows, .. checkRows], disagreement, sideDisagreements), ct);

        var picked = picks.Picks.Take(Room()).Select(p => p.Candidate).ToList();
        return new ScreenedCandidates(picked, new ScreenCounts(rows.Count, checkRows.Count, secondFit, picks.Reaching, picked.Count,
            picks.Error / Math.Abs(picks.Picks[0].Fit) * Core.Domain.Percentage.PerFraction));

        int Room() => Math.Max(1, bag.CandidateLimit - simmed);

        PickRequest RequestOf(IReadOnlyList<ScreenRow> fitted, double leastError, SideValues? leastSideErrors) => options.LossLimit is { } limit
            ? new PickRequest(bag, options.Measure, fitted, Room(), leastError, options.Focus, limit, leastSideErrors)
            : new PickRequest(bag, options.Measure, fitted, Room(), leastError);

        double SideDisagreementOf(RankMeasure side) => DisagreementOf(checks.Select(c => c.Gains!.Value.Of(side)), checkRows.Select(r => r.Gains!.Value.Of(side)), checkRows.Select(r => r.Margins!.Value.Of(side)));
    }

    private static async Task<IReadOnlyList<ScreenRow>> SimAsync(Screening screening, RunPart part, IReadOnlyList<BagCandidate> candidates, int candidatesBefore,
        int candidatesExpected, CancellationToken ct)
    {
        var (engine, worn, settings, options, bag, values, progress) = screening;
        var changes = (await BagChanges.OfAsync(candidates, bag.Selection, worn.Build, values, ct)).Select((c, i) => new RankCandidate(i, c)).ToList();
        var stage = new RankStage(TargetError: 0, MostFights: FightsPerCandidate, MostSurvivors: int.MaxValue);
        var result = await engine.RankAsync(new RankRequest(worn, settings.SeededFor(part), changes,
            options with { Stages = [stage], FullResults = 0 }), progress == null ? null : new ScreenProgress((long)candidatesBefore * FightsPerCandidate, (long)candidatesExpected * FightsPerCandidate, progress), ct);
        return [.. result.Rows.OrderBy(r => r.CandidateId).Select(r => options.LossLimit == null
            ? new ScreenRow(candidates[r.CandidateId!.Value], r.Mean, r.Margin)
            : new ScreenRow(candidates[r.CandidateId!.Value], r.Mean, r.Margin, SidesOf(side => GainOf(side, r)), SidesOf(side => MarginOf(side, r))))];

        SideValues SidesOf(Func<RankMeasure, double> value) => new(value(RankMeasure.Dps), value(options.Focus.Survival!.Value));

        double GainOf(RankMeasure side, RankRow row) => RankGain.OfSide(side, row, result.Base)!.Value.Percent;

        double MarginOf(RankMeasure side, RankRow row) => RankGain.PercentOf(RankGain.MeanOf(row, side)!.Margin, RankGain.MeanOf(result.Base, side)!.Mean);
    }

    private static double DisagreementOf(IEnumerable<double> fits, IEnumerable<double> means, IEnumerable<double> margins)
    {
        var square = fits.Zip(means, (fit, mean) => (mean - fit) * (mean - fit)).Average();
        return Math.Sqrt(Math.Max(0, square - StatFit.NoiseOf(margins)));
    }
}
