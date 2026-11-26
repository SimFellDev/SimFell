namespace FellowshipSim.Core.Engine;

/// <summary>One party member's deaths a fight, by the member's name (<see cref="Domain.PartyMemberSpec.Name"/>).</summary>
public sealed record MemberDeathsReport(string Name, double Deaths);
