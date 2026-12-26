namespace FellowshipSim.Engine.Ranking;

public sealed record RankWorkResult(int Index, int FirstChunk, IReadOnlyList<TargetErrorMoments> Chunks);
