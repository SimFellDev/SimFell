namespace FellowshipSim.Engine.Ranking;

internal sealed class RankingStepProgress(RankingStep step, IReadOnlyList<RankStage> stages, int stepsBefore, int stepCount, IReadOnlyList<RankingStep> steps,
    IProgress<RankingProgress> progress, RankingRound? round = null) : IProgress<RankProgress>
{
    private readonly IReadOnlyList<RankPrecision> _precisions = PrecisionsOf(stages);
    private int _stage;
    private double _share;

    public static IReadOnlyList<RankPrecision> PrecisionsOf(IReadOnlyList<RankStage> stages) => [.. stages.Select(s => s.Precision).OfType<RankPrecision>()];

    public void Report(RankProgress value)
    {
        if (value.IsFullResults && (round != null || step is not (RankingStep.Candidates or RankingStep.WholeGain))) return;
        var share = value.FightsExpected > 0 ? Math.Min(1, (double)value.FightsDone / value.FightsExpected) : 1;
        (_stage, _share) = (value.Stage, value.Stage == _stage ? Math.Max(_share, share) : share);
        progress.Report(new RankingProgress(value.IsFullResults ? RankingStep.FullResults : step, _precisions,
            (stepsBefore + StepsDone(value) + _share) / stepCount, StageOf(value), _share, value.FightsDone, value.FightsExpected,
            value.CandidatesDone, value.Candidates, round, steps));
    }

    private int StepsDone(RankProgress value) => step switch
    {
        RankingStep.Candidates => value.Stage - 1,
        RankingStep.WholeGain when value.IsFullResults => 1,
        _ => 0,
    };

    private RankPrecision? StageOf(RankProgress value)
    {
        if (value.IsFullResults) return null;
        return step switch
        {
            RankingStep.Candidates => stages[value.Stage - 1].Precision,
            RankingStep.WholeGain => stages[^1].Precision,
            _ => null,
        };
    }
}
