namespace FellowshipSim.UI.Build;

public sealed record BuildOption(int Id, string Name, string? IconUrl, bool Modeled = true, int MaxRank = 1, string? Note = null);
