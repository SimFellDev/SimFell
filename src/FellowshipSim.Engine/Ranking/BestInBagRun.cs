using System.Globalization;
using FellowshipSim.Core.Customization;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Import;

namespace FellowshipSim.Engine.Ranking;

public static class BestInBagRun
{
    public const string EmptyBagProblem = "The bag is empty: add the items you own on the Hero tab, or give the profile bag lines.";

    public const string NoCandidatesProblem = "The items picked have no combination besides the gear worn.";

    private const int MostSlotsNamed = 3;

    private readonly record struct SlotOptions(string Label, int Options);

    private sealed record DistinctCandidates(IReadOnlyList<BagCandidate> BesidesWorn, int Distinct);

    public static string? ProblemOf(CharacterBuild build, BagSelection selection)
    {
        if (build.Gear.Count == 0) return DroptimizerRun.NoGearProblem;
        if (build.Bag.Count == 0) return EmptyBagProblem;
        var combinations = BagCombinations.Count(selection);
        var total = new RankingTotal(RankingKind.BestInBag, combinations, 0);
        if (total.IsAboveTheMost) return $"{total.MostText(CultureInfo.InvariantCulture)} {SlotsToReduce(selection)}";
        if (selection.Options.Values.Any(o => o.Count > BagCandidate.MostOptions))
            return $"A slot has at most {BagCandidate.MostOptions} options. {SlotsToReduce(selection)}";
        return combinations == 0 || selection.Options.Values.SelectMany(o => o).All(p => selection.Worn.Any(w => w with { Slot = p.Slot } == p))
            ? NoCandidatesProblem
            : null;
    }

    public static async Task<BestInBagResult> RunAsync(ISimEngine engine, SimcProfile profile, SimSettings settings, BagPicks picks, int candidateLimit,
        RankOptions? options = null, IProgress<RankingProgress>? progress = null, CancellationToken ct = default,
        IModifierValueStore? store = null, RankFocus? focus = null, double? lossLimit = null)
    {
        var worn = profile with { Build = profile.Build.WearingWholeGear() };
        var selection = picks.SelectionOf(worn.Build, settings.MaxLegendaries);
        if (ProblemOf(profile.Build, selection) is { } problem) throw new SimEngineException(problem);

        progress?.Report(new RankingProgress(RankingStep.Combinations, RankingStepProgress.PrecisionsOf(OptionsFor(candidateLimit).Stages), 0,
            Steps: [RankingStep.Combinations, RankingStep.Candidates, RankingStep.FullResults]));
        var role = GameHeroData.ByName(worn.Build.Hero)?.Role ?? Role.Dps;
        var bag = new BagRequest(worn.Build, selection, role != Role.Dps || settings.IncomingDamageFor(role), candidateLimit);
        var enumeration = await engine.EnumerateBagAsync(bag, ct);
        if (enumeration.BesidesWorn == 0) throw new SimEngineException(NoCandidatesProblem);

        var seeded = settings.Seeded();
        var stepsOfValues = enumeration.ChangesCapacity ? 1 : 0;
        var stepsBefore = stepsOfValues + (enumeration.WithinLimit == null ? 1 : 0);
        IReadOnlyList<RankingStep> steps =
        [
            RankingStep.Combinations,
            .. enumeration.ChangesCapacity ? [RankingStep.ModifierValues] : Array.Empty<RankingStep>(),
            .. enumeration.WithinLimit == null ? [RankingStep.Sample] : Array.Empty<RankingStep>(),
            RankingStep.Candidates, RankingStep.FullResults,
        ];
        var ranked = OptionsFor(enumeration.WithinLimit?.Count ?? candidateLimit);
        var values = enumeration.ChangesCapacity
            ? await ModifierValues.MeasureAsync(engine, worn, seeded.SeededFor(RunPart.ModifierValues), ranked.Focus, ProgressOf(RankingStep.ModifierValues, 0), ct, store: store)
            : new Dictionary<Modifier, double>();
        var screened = enumeration.WithinLimit == null
            ? await StatScreen.RunAsync(engine, worn, seeded, ranked, bag, values, ProgressOf(RankingStep.Sample, stepsOfValues), ct)
            : null;
        var simmed = enumeration.WithinLimit ?? screened!.Picked;
        ranked = OptionsFor(simmed.Count);
        var changes = await BagChanges.OfAsync(simmed, selection, worn.Build, values, ct);
        var candidates = simmed.Select((c, i) => new BestInBagCandidate(i + 1, c.Combinations, changes[i])).ToList();
        var result = await engine.RankAsync(
            new RankRequest(worn, seeded.SeededFor(RunPart.Candidates), [.. candidates.Select(c => new RankCandidate(c.Id, c.Change))], ranked),
            ProgressOf(RankingStep.Candidates, stepsBefore), ct);
        return new BestInBagResult(worn, seeded, ranked.Focus,
            new BagCounts(BagCombinations.Count(selection), enumeration.Distinct, candidates.Count, screened?.Counts), candidates, result, ranked.LossLimit?.Percent);

        RankOptions OptionsFor(int count) => options ?? RankOptions.For(RankingKind.BestInBag, worn.Build.Hero, settings, count, focus, lossLimit);

        IProgress<RankProgress>? ProgressOf(RankingStep step, int before) =>
            progress == null ? null : new RankingStepProgress(step, ranked.Stages, before, stepsBefore + ranked.Stages.Count + 1, steps, progress);
    }

    private static string SlotsToReduce(BagSelection selection)
    {
        var slots = selection.Options.GroupBy(o => GearSlots.Kind(o.Key)).Select(k => new SlotOptions(GearSlots.Label(k.First().Key), k.Max(o => o.Value.Count)))
            .Where(s => s.Options > 1).OrderByDescending(s => s.Options).Take(MostSlotsNamed).Select(s => $"{s.Label} ({s.Options})");
        return $"The slots with the most options: {string.Join(", ", slots)}.";
    }
}
