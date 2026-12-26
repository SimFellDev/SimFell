namespace FellowshipSim.Engine.Ranking;

internal sealed class ScreenProgress(long fightsBefore, long fightsExpected, IProgress<RankProgress> progress) : IProgress<RankProgress>
{
    public void Report(RankProgress value) =>
        progress.Report(value with { FightsDone = fightsBefore + value.FightsDone, FightsExpected = fightsExpected });
}
