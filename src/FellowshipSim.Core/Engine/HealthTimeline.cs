namespace FellowshipSim.Core.Engine;

public sealed record HealthTimeline(IReadOnlyList<double> Mean, IReadOnlyList<double> Percentile10);
