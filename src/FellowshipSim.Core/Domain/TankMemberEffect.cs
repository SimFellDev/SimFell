namespace FellowshipSim.Core.Domain;

/// <summary>
/// A tank member's effects on the other members in a sim of a hero with role <see cref="Role.Healer"/>
/// (<see cref="PartyMember.AllyEffects"/>), from <see cref="TankMemberEffects.For"/>. The member casts nothing, so each effect
/// is the share of the logs' allies its hero's casts reach: <see cref="AllyDamageTaken"/> is the multiplier of each enemy hit
/// on a member with no tank shares, the hero among them, and <see cref="AllyMagicDamageTaken"/> multiplies a magic hit besides
/// it. A dead member has none of them.
/// </summary>
public sealed record TankMemberEffect(double AllyDamageTaken = 1.0, double AllyMagicDamageTaken = 1.0);
