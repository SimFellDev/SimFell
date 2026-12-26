namespace FellowshipSim.Core.Engine;

public sealed record FightMeasures(double[] Dps, double[]? Ehrps, double[]? Hps, double UnmitigatedDamage, double DamageTaken, double Seconds);
