namespace FellowshipSim.Engine.Ranking;

public sealed record RankStageReport(int Candidates, int Survivors, bool SurvivorLimitReached, long Fights, double? TargetError = null,
    RankPrecision? Precision = null);
