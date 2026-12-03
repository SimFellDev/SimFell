namespace FellowshipSim.Core.Engine;

public sealed record PartyDeathsReport(IReadOnlyList<MemberDeathsReport> Members, double FightsWithEveryMemberDead);
