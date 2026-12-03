namespace FellowshipSim.Core.Engine;

public sealed record SpiritTimeline(IReadOnlyList<double> Mean, IReadOnlyList<double> Typical, double Max);
