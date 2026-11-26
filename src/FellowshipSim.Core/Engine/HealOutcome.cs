namespace FellowshipSim.Core.Engine;

/// <summary>A heal's random parts (<see cref="IOutcomeSource.ResolveHeal"/>): its crit and its spread multiplier.</summary>
public readonly record struct HealOutcome(bool IsCrit, double Spread = 1.0);
