namespace FellowshipSim.Core.Domain;

/// <summary>
/// An enemy's hit on a party member (<see cref="SimulationContext.DealDamageTo"/>): the enemy, the ability's ID and name,
/// the raw amount before the member's terms, the school, the calculation preset's flags and the periodic flag (a tick of a
/// periodic effect).
/// </summary>
public readonly record struct IncomingHit(EnemyTarget Enemy, int AbilityId, string AbilityName, double Amount, DamageSchool School,
    EffectCalculationFlags Flags, bool Periodic = false);
