namespace FellowshipSim.Engine;

public sealed record OverrideValueName(string Name, double Default, double? Least = 0, double? Most = null, bool IsWhole = false);
