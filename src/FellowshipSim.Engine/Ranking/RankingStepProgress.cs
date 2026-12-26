namespace FellowshipSim.Engine.Ranking;

internal sealed class RankingStepProgress(RankingStep step, int stagesBefore, int stages, IProgress<RankingProgress> progress,
    RankingRound? round = null) : IProgress<RankProgress>
{
    public void Report(RankProgress value) => progress.Report(new RankingProgress(step, stagesBefore, stages, value, round));
}
