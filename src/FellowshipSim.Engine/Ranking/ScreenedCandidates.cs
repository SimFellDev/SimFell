namespace FellowshipSim.Engine.Ranking;

public sealed record ScreenedCandidates(IReadOnlyList<BagCandidate> Picked, ScreenCounts Counts);
