namespace FellowshipSim.Engine.Ranking;

public sealed record ScreenPick(BagCandidate Candidate, double Fit, SideValues? Gains = null);
