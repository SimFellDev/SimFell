namespace FellowshipSim.Core.Domain;

/// <summary>
/// A tank member's effects on the enemies in a sim of a hero with role <see cref="Role.Healer"/>
/// (<see cref="PartyMember.EnemyEffects"/>), from <see cref="TankMemberEffects.For"/>. The member casts nothing, so each effect
/// is the share of the logs' enemies its hero's casts reach:
/// <list type="bullet">
/// <item><see cref="EnemyAttackSpeed"/>: the AttackSpeed multiplier of each enemy in combat with no crowd control immunity
/// (<see cref="EnemyTarget.CrowdControlImmune"/>), read as an auto attack's cooldown starts.</item>
/// <item><see cref="EnemyDamageScale"/>: the DamageScale multiplier of each enemy's hits.</item>
/// <item><see cref="InterruptShare"/>: the share of the enemies' interruptible casts and channels the member interrupts,
/// <see cref="InterruptSeconds"/> after their start, with no interrupt within <see cref="InterruptCooldownSeconds"/> of the
/// one before: the cooldown of the hero's interrupt ability.</item>
/// </list>
/// A dead member has none of them.
/// </summary>
public sealed record TankMemberEffect(double EnemyAttackSpeed, double EnemyDamageScale, double InterruptShare, double InterruptSeconds,
    double InterruptCooldownSeconds);
