namespace FellowshipSim.Core.Engine;

public readonly record struct HealOutcome(bool IsCrit, double Spread = 1.0);
