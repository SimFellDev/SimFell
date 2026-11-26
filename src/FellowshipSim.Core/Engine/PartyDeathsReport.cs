namespace FellowshipSim.Core.Engine;

/// <summary>
/// The deaths of the party's members other than the hero over a sim's fights: <see cref="Members"/> has each member that
/// took a hit or died, with its deaths a fight, and <see cref="FightsWithEveryMemberDead"/> is the share of fights (0 to 1)
/// with every member of the party, the hero among them, dead at one time.
/// </summary>
public sealed record PartyDeathsReport(IReadOnlyList<MemberDeathsReport> Members, double FightsWithEveryMemberDead);
