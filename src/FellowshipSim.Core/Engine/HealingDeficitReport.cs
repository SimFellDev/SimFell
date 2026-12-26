namespace FellowshipSim.Core.Engine;

public sealed record HealingDeficitReport(double PerSecond, double HeroPerSecond, IReadOnlyList<MemberHealingDeficitReport> Members, IReadOnlyList<double> Timeline);
