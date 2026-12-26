namespace FellowshipSim.Engine.Ranking;

public sealed record ScreenPicks(IReadOnlyList<ScreenPick> Picks, int Reaching, double Error, SideValues? SideErrors = null);
