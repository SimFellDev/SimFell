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
        if (combinations > BagCombinations.CombinationLimit)
            return $"The bag has {combinations:N0} combinations, and the limit is {BagCombinations.CombinationLimit:N0}. {SlotsToReduce(selection)}";
        if (selection.Options.Values.Any(o => o.Count > BagCandidate.MostOptions))
            return $"A slot has at most {BagCandidate.MostOptions} options. {SlotsToReduce(selection)}";
        return combinations == 0 || selection.Options.Values.SelectMany(o => o).All(p => selection.Worn.Any(w => w with { Slot = p.Slot } == p))
            ? NoCandidatesProblem
            : null;
    }

    public static async Task<BestInBagResult> RunAsync(ISimEngine engine, SimcProfile profile, SimSettings settings, BagPicks picks, int candidateLimit,
        RankOptions? options = null, IProgress<RankingProgress>? progress = null, CancellationToken ct = default)
    {
        var worn = profile with { Build = profile.Build.WearingWholeGear() };
        var selection = picks.SelectionOf(worn.Build, settings.MaxLegendaries);
        if (ProblemOf(profile.Build, selection) is { } problem) throw new SimEngineException(problem);
        OverrideCheck.ThrowOnProblem(profile.Build, settings.Overrides);

        var ranked = options ?? RankOptions.For(worn.Build.Hero, settings);
        progress?.Report(new RankingProgress(RankingStep.Combinations, 0, ranked.Stages.Count, new RankProgress(1, 1, 0, 0)));
        var role = GameHeroData.ByName(worn.Build.Hero)?.Role ?? Role.Dps;
        var bag = new BagRequest(worn.Build, selection, role != Role.Dps || settings.IncomingDamageFor(role), candidateLimit);
        var enumeration = await engine.EnumerateBagAsync(bag, ct);
        if (enumeration.BesidesWorn == 0) throw new SimEngineException(NoCandidatesProblem);

        var stagesOfValues = enumeration.ChangesCapacity ? 1 : 0;
        var stagesBefore = stagesOfValues + (enumeration.WithinLimit == null ? 1 : 0);
        var stages = stagesBefore + ranked.Stages.Count;
        var values = enumeration.ChangesCapacity
            ? await ModifierValues.MeasureAsync(engine, worn, settings, ranked.Measure, ProgressOf(RankingStep.ModifierValues, 0), ct)
            : new Dictionary<Modifier, double>();
        var screened = enumeration.WithinLimit == null
            ? await StatScreen.RunAsync(engine, worn, settings, ranked, bag, values, ProgressOf(RankingStep.Sample, stagesOfValues), ct)
            : null;
        var simmed = enumeration.WithinLimit ?? screened!.Picked;
        var changes = await BagChanges.OfAsync(simmed, selection, worn.Build, values, ct);
        var candidates = simmed.Select((c, i) => new BestInBagCandidate(i + 1, c.Combinations, changes[i])).ToList();
        var result = await engine.RankAsync(
            new RankRequest(worn, settings, [.. candidates.Select(c => new RankCandidate(c.Id, c.Change))], ranked),
            ProgressOf(RankingStep.Candidates, stagesBefore), ct);
        return new BestInBagResult(worn, settings, ranked.Measure,
            new BagCounts(BagCombinations.Count(selection), enumeration.Distinct, candidates.Count, screened?.Counts), candidates, result);

        IProgress<RankProgress>? ProgressOf(RankingStep step, int before) =>
            progress == null ? null : new RankingStepProgress(step, before, stages, progress);
    }

    private static string SlotsToReduce(BagSelection selection)
    {
        var slots = selection.Options.GroupBy(o => GearSlots.Kind(o.Key)).Select(k => new SlotOptions(GearSlots.Label(k.First().Key), k.Max(o => o.Value.Count)))
            .Where(s => s.Options > 1).OrderByDescending(s => s.Options).Take(MostSlotsNamed).Select(s => $"{s.Label} ({s.Options})");
        return $"The slots with the most options: {string.Join(", ", slots)}.";
    }
}
