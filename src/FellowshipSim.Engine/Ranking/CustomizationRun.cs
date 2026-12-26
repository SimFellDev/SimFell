using FellowshipSim.Core.Customization;
using FellowshipSim.Core.Customization.Gems;
using FellowshipSim.Core.Import;

namespace FellowshipSim.Engine.Ranking;

public static class CustomizationRun
{
    public const string NoKindsProblem = "Check a kind of customization to change.";

    public const string OverCapacityProblem = "The build has more modifiers than its gear holds: take some off on the Hero tab, or remove them from the profile.";

    public const string NoCandidatesProblem = "The kinds checked have no change to try on this build.";

    private const int StepsOfWholeGain = 2;

    public static int CandidatesOf(CharacterBuild start, CustomizationOptions options) =>
        CustomizationCandidates.Of(start, options, new Dictionary<Modifier, double>()).Count;

    public static string? ProblemOf(CharacterBuild build, CustomizationOptions options)
    {
        if (build.Gear.Count == 0) return DroptimizerRun.NoGearProblem;
        if (options.Kinds.Count == 0) return NoKindsProblem;
        var start = StartOf(build, options);
        if (!new BuildModifiers(start).Fits(GearCapacity.Of(start))) return OverCapacityProblem;
        return CandidatesOf(start, options) == 0 ? NoCandidatesProblem : null;
    }

    public static CharacterBuild StartOf(CharacterBuild build, CustomizationOptions options)
    {
        var worn = build.WearingWholeGear();
        if (!options.Kinds.Contains(CustomizationKind.Gems) || options.GemTiers is not { } tiers || worn.SocketedGemIds.Count == 0) return worn;
        IReadOnlyList<int> gems = [.. worn.SocketedGemIds.Select((id, i) => tiers.ElementAtOrDefault(i) is { } tier ? InTier(id, tier) : id)];
        return gems.SequenceEqual(worn.SocketedGemIds) ? worn : new BuildChange(SocketedGemIds: gems).ApplyTo(worn);
    }

    private static int InTier(int id, int tier) =>
        GemItem.Find(id) is { } gem ? GemItem.All.Single(g => g.Color == gem.Color && g.Power == tier).Id : id;

    public static async Task<CustomizationResult> RunAsync(ISimEngine engine, SimcProfile profile, SimSettings settings, CustomizationOptions customizations,
        RankOptions? options = null, IProgress<RankingProgress>? progress = null, CancellationToken ct = default,
        IModifierValueStore? store = null, RankFocus? focus = null, double? lossLimit = null)
    {
        if (ProblemOf(profile.Build, customizations) is { } problem) throw new SimEngineException(problem);
        var first = profile with { Build = StartOf(profile.Build, customizations) };
        var ranked = options ?? RankOptions.For(RankingKind.Customizations, first.Build.Hero, settings, CandidatesOf(first.Build, customizations), focus, lossLimit);
        var kinds = customizations.ModifierKinds;
        IReadOnlyList<RankStage> lastStage = [ranked.Stages[^1]];
        var stepsOfValues = kinds.Count > 0 ? 1 : 0;
        var stepsOfRound = stepsOfValues + ranked.Stages.Count;
        var allSteps = customizations.MostRounds * stepsOfRound + StepsOfWholeGain;
        IReadOnlyList<RankingStep> stepsOfRun = [.. kinds.Count > 0 ? [RankingStep.ModifierValues] : Array.Empty<RankingStep>(), RankingStep.Candidates, RankingStep.WholeGain, RankingStep.FullResults];
        var seeded = settings.Seeded();

        var current = first;
        var steps = new List<CustomizationStep>();
        var rounds = 0;
        var candidates = 0;
        var fights = 0L;
        var limitLeft = ranked.LossLimit;
        var stoppedByTheLimit = false;
        while (rounds < customizations.MostRounds)
        {
            var before = rounds * stepsOfRound;
            rounds++;
            var values = kinds.Count > 0
                ? await ModifierValues.MeasureAsync(engine, current, seeded.SeededFor(RunPart.ModifierValues, rounds), ranked.Focus, ProgressOf(RankingStep.ModifierValues, before), ct, kinds, store)
                : new Dictionary<Modifier, double>();
            var changes = CustomizationCandidates.Of(current.Build, customizations, values);
            if (changes.Count == 0) break;
            var result = await engine.RankAsync(new RankRequest(current, seeded.SeededFor(RunPart.Candidates, rounds) with { Iterations = 1, TargetError = 0 }, [.. changes.Select((c, i) => new RankCandidate(i, c))],
                ranked with { FullResults = 0, LossLimit = limitLeft }), ProgressOf(RankingStep.Candidates, before + stepsOfValues), ct);
            candidates += changes.Count;
            fights += result.Stages.Sum(s => s.Fights);
            var best = result.Rows[0];
            if (RankComparison.Verdict(ranked.Measure, best, result.Base) <= 0 || limitLeft?.OverOf(ranked.Focus, best, result.Base) != null)
            {
                stoppedByTheLimit = result.Rows.Any(r => RankComparison.Verdict(ranked.Measure, r, result.Base) > 0 && limitLeft?.OverOf(ranked.Focus, r, result.Base) != null);
                break;
            }
            limitLeft = limitLeft?.After(result.Base, best);
            var change = changes[best.CandidateId!.Value];
            var next = change.ApplyTo(current.Build);
            steps.Add(StepOf(current.Build, next, change, result.Base, best));
            current = current with { Build = next };
        }

        var final = await engine.RankAsync(new RankRequest(first, seeded.SeededFor(RunPart.WholeGain),
                steps.Count == 0 ? [] : [new RankCandidate(CustomizationResult.BestId, CustomizationDifference.ChangeOf(first.Build, current.Build))],
                ranked with { Stages = lastStage, FullResults = 1 }),
            progress == null ? null : new RankingStepProgress(RankingStep.WholeGain, ranked.Stages, allSteps - StepsOfWholeGain, allSteps, stepsOfRun, progress), ct);
        return new CustomizationResult(first, current.Build, seeded, ranked.Focus,
            new CustomizationSteps(steps, rounds, steps.Count == customizations.MostRounds, candidates, fights, stoppedByTheLimit), final,
            !first.Build.SocketedGemIds.SequenceEqual(profile.Build.SocketedGemIds), ranked.LossLimit?.Percent);

        IProgress<RankProgress>? ProgressOf(RankingStep step, int stepsBefore) => progress == null
            ? null
            : new RankingStepProgress(step, ranked.Stages, stepsBefore, allSteps, stepsOfRun, progress, new RankingRound(rounds, customizations.MostRounds));
    }

    private static CustomizationStep StepOf(CharacterBuild before, CharacterBuild after, BuildChange change, RankRow rowBefore, RankRow rowAfter)
    {
        var difference = CustomizationDifference.Of(before, after);
        var reroll = TreeRerolls.Of(before, after);
        return new CustomizationStep(change, difference, rowBefore, rowAfter, reroll, reroll == TreeReroll.None ? CustomizationCost.Of(difference.Added) : null);
    }
}
