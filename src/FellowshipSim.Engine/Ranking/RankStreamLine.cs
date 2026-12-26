namespace FellowshipSim.Engine.Ranking;

public sealed record RankStreamLine(RankProgress? Progress = null, RankResult? Result = null, string? Error = null)
    : StreamLine<RankProgress, RankResult>(Progress, Result, Error);
