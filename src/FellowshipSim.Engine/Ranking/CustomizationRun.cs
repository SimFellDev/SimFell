using FellowshipSim.Core.Customization;
using FellowshipSim.Core.Customization.Gems;
using FellowshipSim.Core.Import;

namespace FellowshipSim.Engine.Ranking;

public static class CustomizationRun
{
    public const string NoKindsProblem = "Check a kind of customization to change.";

    public const string OverCapacityProblem = "The build has more modifiers than its gear holds: take some off on the Hero tab, or remove them from the profile.";

    public const string NoCandidatesProblem = "The kinds checked have no change to try on this build.";

    public const int MostInLastStage = 5;

    private const int FinalSeedOffset = 2_000_000;

    public static RankOptions OptionsFor(string hero, SimSettings settings)
    {
        var options = RankOptions.For(hero, settings);
        var earlier = options.Stages.SkipLast(1).ToList();
        return options with { Stages = [.. earlier.SkipLast(1), earlier[^1] with { MostSurvivors = MostInLastStage }, options.Stages[^1]] };
    }

    public static string? ProblemOf(CharacterBuild build, CustomizationOptions options)
    {
        if (build.Gear.Count == 0) return DroptimizerRun.NoGearProblem;
        if (options.Kinds.Count == 0) return NoKindsProblem;
        var start = StartOf(build, options);
        if (!new BuildModifiers(start).Fits(GearCapacity.Of(start))) return OverCapacityProblem;
        return CustomizationCandidates.Of(start, options, new Dictionary<Modifier, double>()).Count == 0 ? NoCandidatesProblem : null;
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
        RankOptions? options = null, IProgress<RankingProgress>? progress = null, CancellationToken ct = default)
    {
        if (ProblemOf(profile.Build, customizations) is { } problem) throw new SimEngineException(problem);
        OverrideCheck.ThrowOnProblem(profile.Build, settings.Overrides);
        var ranked = options ?? OptionsFor(profile.Build.Hero, settings);
        var first = profile with { Build = StartOf(profile.Build, customizations) };
        var kinds = customizations.ModifierKinds;
        var stagesOfValues = kinds.Count > 0 ? 1 : 0;
        var stagesOfRound = stagesOfValues + ranked.Stages.Count;
        var stages = customizations.MostRounds * stagesOfRound + 1;
        var roundSettings = settings with { Iterations = 1, TargetError = 0 };

        var current = first;
        var steps = new List<CustomizationStep>();
        var rounds = 0;
        while (rounds < customizations.MostRounds)
        {
            var before = rounds * stagesOfRound;
            rounds++;
            var values = kinds.Count > 0
                ? await ModifierValues.MeasureAsync(engine, current, settings, ranked.Measure, ProgressOf(RankingStep.ModifierValues, before), ct, kinds)
                : new Dictionary<Modifier, double>();
            var changes = CustomizationCandidates.Of(current.Build, customizations, values);
            if (changes.Count == 0) break;
            var result = await engine.RankAsync(new RankRequest(current, roundSettings, [.. changes.Select((c, i) => new RankCandidate(i, c))],
                ranked with { FullResults = 0 }), ProgressOf(RankingStep.Candidates, before + stagesOfValues), ct);
            var best = result.Rows[0];
            if (RankComparison.Verdict(ranked.Measure, best, result.Base) <= 0) break;
            var change = changes[best.CandidateId!.Value];
            var next = change.ApplyTo(current.Build);
            steps.Add(StepOf(current.Build, next, change, result.Base, best));
            current = current with { Build = next };
        }

        var final = await engine.RankAsync(new RankRequest(first, settings with { FirstSeed = settings.FirstSeed + FinalSeedOffset },
                steps.Count == 0 ? [] : [new RankCandidate(CustomizationResult.BestId, CustomizationDifference.ChangeOf(first.Build, current.Build))],
                ranked with { Stages = [ranked.Stages[^1]], FullResults = 1 }),
            progress == null ? null : new RankingStepProgress(RankingStep.WholeGain, stages - 1, stages, progress), ct);
        return new CustomizationResult(first, current.Build, settings, ranked.Measure,
            new CustomizationSteps(steps, rounds, steps.Count == customizations.MostRounds), final,
            !first.Build.SocketedGemIds.SequenceEqual(profile.Build.SocketedGemIds));

        IProgress<RankProgress>? ProgressOf(RankingStep step, int stagesBefore) => progress == null
            ? null
            : new RankingStepProgress(step, stagesBefore, stages, progress, new RankingRound(rounds, customizations.MostRounds));
    }

    private static CustomizationStep StepOf(CharacterBuild before, CharacterBuild after, BuildChange change, RankRow rowBefore, RankRow rowAfter)
    {
        var difference = CustomizationDifference.Of(before, after);
        var reroll = TreeRerolls.Of(before, after);
        return new CustomizationStep(change, difference, rowBefore, rowAfter, reroll, reroll == TreeReroll.None ? CustomizationCost.Of(difference.Added) : null);
    }
}
