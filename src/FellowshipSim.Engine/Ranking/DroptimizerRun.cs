using FellowshipSim.Core.Customization;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Import;

namespace FellowshipSim.Engine.Ranking;

public static class DroptimizerRun
{
    public const string NoGearProblem = "The build has no gear: wear its items on the Hero tab, or give the profile gear lines.";

    public const string NoCandidatesProblem = "The dungeons picked drop no item that changes the build.";

    public static async Task<DroptimizerResult> RunAsync(ISimEngine engine, SimcProfile profile, SimSettings settings, DungeonRun run,
        IReadOnlyList<string> dungeons, RankOptions? options = null, IProgress<RankingProgress>? progress = null, CancellationToken ct = default,
        IModifierValueStore? store = null, RankFocus? focus = null, double? lossLimit = null)
    {
        if (profile.Build.Gear.Count == 0) throw new SimEngineException(NoGearProblem);
        var worn = profile with { Build = profile.Build.WearingWholeGear() };
        var candidates = CandidatesWith(new Dictionary<Modifier, double>());
        if (candidates.Rows.Count == 0) throw new SimEngineException(run.DropsItsDungeonsItems ? NoCandidatesProblem : $"A {run.Title} run drops no item that changes the build.");

        var ranked = options ?? RankOptions.For(RankingKind.Droptimizer, profile.Build.Hero, settings, candidates.Rows.Count, focus, lossLimit);
        var seeded = settings.Seeded();
        var stepsOfValues = candidates.ChangesCapacity ? 1 : 0;
        var stepCount = stepsOfValues + ranked.Stages.Count + 1;
        IReadOnlyList<RankingStep> steps = [.. candidates.ChangesCapacity ? [RankingStep.ModifierValues] : Array.Empty<RankingStep>(), RankingStep.Candidates, RankingStep.FullResults];
        if (candidates.ChangesCapacity)
        {
            candidates = CandidatesWith(await ModifierValues.MeasureAsync(engine, worn, seeded.SeededFor(RunPart.ModifierValues), ranked.Focus,
                ProgressOf(RankingStep.ModifierValues, 0), ct, store: store));
        }
        var result = await engine.RankAsync(
            new RankRequest(worn, seeded.SeededFor(RunPart.Candidates), [.. candidates.Rows.Select(c => new RankCandidate(c.Id, c.Change))], ranked),
            ProgressOf(RankingStep.Candidates, stepsOfValues), ct);
        return new DroptimizerResult(worn, seeded, run, dungeons, ranked.Focus, candidates, result, ranked.LossLimit?.Percent);

        IProgress<RankProgress>? ProgressOf(RankingStep step, int before) =>
            progress == null ? null : new RankingStepProgress(step, ranked.Stages, before, stepCount, steps, progress);

        DropCandidates CandidatesWith(IReadOnlyDictionary<Modifier, double> values) =>
            DropCandidates.For(worn.Build, run, dungeons, settings.DropTempers, settings.MaxLegendaries, values);
    }
}
