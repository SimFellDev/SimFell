namespace FellowshipSim.Engine.Ranking;

public sealed record BagCounts(long Combinations, int Distinct, int Simmed, ScreenCounts? Screen = null);
