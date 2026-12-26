namespace FellowshipSim.Engine.Ranking;

public sealed record RankResult(RankRow Base, IReadOnlyList<RankRow> Rows, IReadOnlyList<RankStageReport> Stages, IReadOnlyList<RankedResult> Results,
    double? BaseDtps = null);
