namespace FellowshipSim.Engine.Balance;

public sealed record BalanceSettings(int Iterations, double TargetError = 0, int FirstSeed = 1, int? DegreeOfParallelism = null);
