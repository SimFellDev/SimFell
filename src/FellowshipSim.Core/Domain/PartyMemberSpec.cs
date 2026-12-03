namespace FellowshipSim.Core.Domain;

public sealed record PartyMemberSpec(string Name, Role Role, string Hero, double Stamina, double Armor, DamageTakenShares? DamageTaken = null,
    double OwnDamageTaken = 1.0, double Sustain = 1.0, double PrimaryStat = 0, double CritRating = 0, double HasteRating = 0,
    double ExpertiseRating = 0, double SpiritRating = 0);
