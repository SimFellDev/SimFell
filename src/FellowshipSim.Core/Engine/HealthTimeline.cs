namespace FellowshipSim.Core.Engine;

/// <summary>
/// The hero's health share (0 to 1) at the start of each second, over a sim's sampled fights (the run's first
/// <c>FightRecorder.SpanFights</c> by seed) still going at that second: <see cref="Mean"/> and <see cref="Percentile10"/>,
/// the 10th percentile.
/// </summary>
public sealed record HealthTimeline(IReadOnlyList<double> Mean, IReadOnlyList<double> Percentile10);
