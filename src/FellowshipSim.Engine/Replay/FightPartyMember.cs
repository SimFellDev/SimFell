namespace FellowshipSim.Engine.Replay;

/// <summary>
/// A player of a fight's party: the report's actor ID, name and hero (<c>master_data.actors[].subType</c>), and the totals
/// of the player's <c>combatantinfo</c> event: maximum health, Armor, Stamina and the ratings, with the gear, gems and
/// talents counted in.
/// </summary>
public sealed record FightPartyMember(int ActorId, string Name, string Hero, double MaxHealth, double Armor, double Stamina,
    double CritRating, double HasteRating, double ExpertiseRating, double SpiritRating);
