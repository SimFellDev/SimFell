namespace FellowshipSim.Engine.Ranking;

public sealed record RankingGroup(string? Title, IReadOnlyList<RankingLine> Lines, DungeonGain? Gain = null);
