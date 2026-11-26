namespace FellowshipSim.Core.Engine;

/// <summary>
/// The chances of an enemy's hit on a party member (<see cref="IOutcomeSource.ResolveIncomingHit"/>), each 0 where the hit's
/// preset has no flag of it: a miss, the member's dodge, parry and block, and the enemy's crit.
/// </summary>
public readonly record struct IncomingHitChances(double Miss, double Dodge, double Parry, double Block, double Crit);
