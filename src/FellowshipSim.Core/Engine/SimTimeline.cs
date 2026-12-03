namespace FellowshipSim.Core.Engine;

public sealed record SimTimeline(
    IReadOnlyList<double> Damage,
    IReadOnlyList<double> DamageLow,
    IReadOnlyList<double> DamageHigh,
    IReadOnlyList<double> Dps,
    IReadOnlyList<double> DpsLow,
    IReadOnlyList<double> DpsHigh,
    double RollingSeconds,
    IReadOnlyList<double>? PartyDps = null)
{
    public const double WindowSeconds = 10.0;
}
