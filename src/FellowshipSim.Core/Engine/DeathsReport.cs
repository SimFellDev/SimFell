namespace FellowshipSim.Core.Engine;

public sealed record DeathsReport(
    double Deaths,
    double FightsWithDeath,
    double? FirstDeathTime,
    double SecondsDead,
    IReadOnlyList<DeathCauseReport> ByAbility);
