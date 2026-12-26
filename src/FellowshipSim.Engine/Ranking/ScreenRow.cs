namespace FellowshipSim.Engine.Ranking;

public sealed record ScreenRow(BagCandidate Candidate, double Mean, double Margin, SideValues? Gains = null, SideValues? Margins = null);
