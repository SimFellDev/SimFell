namespace FellowshipSim.Engine.Ranking;

public sealed record RankingGroup(string? Title, IReadOnlyList<RankingLine> Lines, DungeonGain? Gain = null, int? CurrentBuildAt = null, string? Explanation = null,
    int? OverTheLimitAt = null);
