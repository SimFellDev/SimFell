namespace FellowshipSim.Engine.Replay;

/// <summary>
/// A player of a fight's party: the report's actor ID, name and hero (<c>master_data.actors[].subType</c>), and the totals
/// of the player's <c>combatantinfo</c> event: maximum health, Armor, Stamina and the ratings, with the gear, gems and
/// talents counted in. A player with no <c>combatantinfo</c> has <see cref="HasCombatantInfo"/> false, the highest
/// <c>maxHitPoints</c> of its <c>targetResources</c> as its maximum health, and 0 for the Armor, the Stamina and the ratings.
/// </summary>
public sealed record FightPartyMember(int ActorId, string Name, string Hero, double MaxHealth, double Armor, double Stamina,
    double CritRating, double HasteRating, double ExpertiseRating, double SpiritRating, bool HasCombatantInfo = true);
