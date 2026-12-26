namespace FellowshipSim.Engine.Ranking;

public sealed record RankChunk(double[] Dps, float[]? Survival = null, double UnmitigatedDamage = 0, double DamageTaken = 0, double Seconds = 0);
