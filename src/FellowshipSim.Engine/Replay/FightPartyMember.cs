namespace FellowshipSim.Engine.Replay;

public sealed record FightPartyMember(int ActorId, string Name, string Hero, double MaxHealth, double Armor, double Stamina,
    double CritRating, double HasteRating, double ExpertiseRating, double SpiritRating, bool HasCombatantInfo = true, double PrimaryStat = 0);
