namespace FellowshipSim.Core.Engine;

public sealed record MemberDeathsReport(string Name, double Deaths, IReadOnlyList<DeathCauseReport>? ByAbility = null);
