using FellowshipSim.Core.Customization;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Import;

namespace FellowshipSim.Engine.Ranking;

public static class DroptimizerRun
{
    public const string NoGearProblem = "The build has no gear: wear its items on the Hero tab, or give the profile gear lines.";

    public const string NoCandidatesProblem = "The dungeons picked drop no item that changes the build.";

    public static RankOptions OptionsFor(string hero, SimSettings settings)
    {
        var options = RankOptions.For(hero, settings);
        return options with { Stages = [options.Stages[0] with { SurvivorsReach = RankReach.Base }, .. options.Stages.Skip(1)] };
    }

    public static async Task<DroptimizerResult> RunAsync(ISimEngine engine, SimcProfile profile, SimSettings settings, DungeonRun run,
        IReadOnlyList<string> dungeons, RankOptions? options = null, IProgress<RankingProgress>? progress = null, CancellationToken ct = default)
    {
        if (profile.Build.Gear.Count == 0) throw new SimEngineException(NoGearProblem);
        OverrideCheck.ThrowOnProblem(profile.Build, settings.Overrides);
        var ranked = options ?? OptionsFor(profile.Build.Hero, settings);
        var worn = profile with { Build = profile.Build.WearingWholeGear() };
        var candidates = CandidatesWith(new Dictionary<Modifier, double>());
        if (candidates.Rows.Count == 0) throw new SimEngineException(run.DropsItsDungeonsItems ? NoCandidatesProblem : $"A {run.Title} run drops no item that changes the build.");

        var stagesBefore = candidates.ChangesCapacity ? 1 : 0;
        var stages = stagesBefore + ranked.Stages.Count;
        if (candidates.ChangesCapacity)
        {
            candidates = CandidatesWith(await ModifierValues.MeasureAsync(engine, worn, settings, ranked.Measure,
                progress == null ? null : new RankingStepProgress(RankingStep.ModifierValues, 0, stages, progress), ct));
        }
        var result = await engine.RankAsync(
            new RankRequest(worn, settings, [.. candidates.Rows.Select(c => new RankCandidate(c.Id, c.Change))], ranked),
            progress == null ? null : new RankingStepProgress(RankingStep.Candidates, stagesBefore, stages, progress), ct);
        return new DroptimizerResult(worn, settings, run, dungeons, ranked.Measure, candidates, result);

        DropCandidates CandidatesWith(IReadOnlyDictionary<Modifier, double> values) =>
            DropCandidates.For(worn.Build, run, dungeons, settings.DropTempers, settings.MaxLegendaries, values);
    }
}
