namespace FellowshipSim.Engine.Replay;

public sealed record DriftMetrics(int Checks, double Net, double Gross, int Cancelling, IReadOnlyList<DriftAbility> Abilities);
