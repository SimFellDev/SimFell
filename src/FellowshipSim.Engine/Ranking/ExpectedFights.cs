using FellowshipSim.Core.Customization;
using FellowshipSim.Core.Import;

namespace FellowshipSim.Engine.Ranking;

public static class ExpectedFights
{
    private readonly record struct SurvivorShares(double ReachTheBase, double ReachTheLeader);

    private readonly record struct RoundShares(double AfterStageOne, double AfterStageTwo);

    private static readonly SurvivorShares DpsShares = new(0.7, 0.005);

    private static readonly SurvivorShares EhrpsShares = new(0.9, 0.2);

    private static readonly SurvivorShares HpsShares = new(0.9, 0.2);

    private static readonly RoundShares DpsRoundShares = new(0.5, 0.035);

    private static readonly RoundShares SurvivalRoundShares = new(0.3, 0.05);

    public static long OfCandidate(RankStage stage, MeasuredFights measured, double seconds = MeasuredFights.SpeedSeconds)
    {
        var share = DpsMoments.ConfidenceZScore * measured.DeviationPercentAt(seconds) / stage.TargetError;
        return Math.Clamp((long)Math.Ceiling(share * share / RankSims.ChunkFights) * RankSims.ChunkFights, RankSims.ChunkFights, stage.MostFights);
    }

    public static long OfDroptimizer(CharacterBuild build, SimSettings settings, DropCandidates candidates)
    {
        var options = DroptimizerRun.OptionsFor(build.Hero, settings);
        var shares = options.Measure switch
        {
            RankMeasure.Ehrps => EhrpsShares,
            RankMeasure.Hps => HpsShares,
            _ => DpsShares,
        };
        return OfRanking(build, settings, options, stage => stage.SurvivorsReach == RankReach.Base ? shares.ReachTheBase : shares.ReachTheLeader,
            candidates.Rows.Count, candidates.ChangesCapacity ? ModifierValues.Changes(build).Count : 0);
    }

    public static long OfCustomizationRound(CharacterBuild build, SimSettings settings, CustomizationOptions customizations)
    {
        var options = CustomizationRun.OptionsFor(build.Hero, settings) with { FullResults = 0 };
        var start = CustomizationRun.StartOf(build, customizations);
        var candidates = CustomizationCandidates.Of(start, customizations, new Dictionary<Modifier, double>()).Count;
        var kinds = customizations.ModifierKinds;
        var shares = options.Measure == RankMeasure.Dps ? DpsRoundShares : SurvivalRoundShares;
        return OfRanking(build, settings with { TargetError = 0, Iterations = 0 }, options, stage => stage == options.Stages[0] ? shares.AfterStageOne : shares.AfterStageTwo,
            candidates, kinds.Count > 0 ? ModifierValues.Changes(start, kinds).Count : 0);
    }

    public static long MostOfBag(CharacterBuild build, SimSettings settings, BagSelection selection, int candidateLimit) =>
        OfRanking(build, settings, RankOptions.For(build.Hero, settings), _ => 1, (int)Math.Min(BagCombinations.Count(selection), candidateLimit),
            new CandidateReader(selection, armorCounts: false).CapacityVaries ? ModifierValues.Changes(build).Count : 0);

    private static long OfRanking(CharacterBuild build, SimSettings settings, RankOptions options, Func<RankStage, double> shareAfter, int candidates, int values)
    {
        var measured = MeasuredFights.Of(build.Hero, options.Measure);
        var fights = values > 0 ? (values + 1) * OfCandidate(ModifierValues.StageFor(options.Measure), measured, settings.DurationSeconds) : 0;
        var inStage = (double)candidates;
        var before = 0L;
        foreach (var stage in options.Stages)
        {
            var each = OfCandidate(stage, measured, settings.DurationSeconds);
            fights += (long)((inStage + 1) * (each - before));
            before = each;
            inStage = Math.Min(stage.MostSurvivors, Math.Ceiling(candidates * shareAfter(stage)));
        }
        return settings.TargetError > 0 ? fights : fights + (Math.Min(options.FullResults, candidates) + 1L) * settings.Iterations;
    }
}
