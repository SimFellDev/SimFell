namespace FellowshipSim.Core.Engine;

/// <summary>
/// A heal before its random parts (<see cref="IOutcomeSource.ResolveHeal"/>): its caster, the member it heals, its ability's
/// ID, whether it can crit, its crit chance and its spread (the preset's <c>DefaultSpread</c>; 0 rolls none).
/// </summary>
public readonly record struct HealRequest(Hero Source, PartyMember Member, int AbilityId, bool CanCrit, double CritChance, double Spread);
