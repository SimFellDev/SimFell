namespace FellowshipSim.Core.Domain;

/// <summary>
/// One member of a fight's party: its name, role, the name of its hero record, and its Stamina and Armor. A member with
/// role <see cref="Role.Tank"/> and <see cref="DamageTaken"/> takes each enemy hit as its raw amount times the share of the
/// hit's class (<see cref="SimulationContext.DealDamageTo"/>); null takes each hit through the damage-taken formula. A tank
/// member's <see cref="WeaponAbilityId"/> (0 for none) and hero give its effects on the enemies
/// (<see cref="TankMemberEffects.For"/>). <see cref="OwnDamageTaken"/> is the share of the formula's damage a member takes
/// for its own mitigation and healing (<see cref="DpsMemberDamageTaken"/> for a DPS member of a party line); 1 for none.
/// </summary>
public sealed record PartyMemberSpec(string Name, Role Role, string Hero, double Stamina, double Armor, DamageTakenShares? DamageTaken = null,
    int WeaponAbilityId = 0, double OwnDamageTaken = 1.0);
