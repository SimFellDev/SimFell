namespace FellowshipSim.Core.Engine;

public sealed record AbilityReport(
    string Name,
    double Damage,
    double Dps,
    double Casts,
    double Hits,
    double CritChance,
    double AverageHit,
    int Id = 0,
    string? Group = null);
