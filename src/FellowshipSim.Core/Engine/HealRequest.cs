namespace FellowshipSim.Core.Engine;

public readonly record struct HealRequest(Hero Source, PartyMember Member, int AbilityId, bool CanCrit, double CritChance, double Spread);
