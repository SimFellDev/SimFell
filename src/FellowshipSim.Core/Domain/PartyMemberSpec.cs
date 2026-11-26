namespace FellowshipSim.Core.Domain;

/// <summary>
/// One member of a fight's party: its name, role, the name of its hero record, and its Stamina and Armor.
/// </summary>
public sealed record PartyMemberSpec(string Name, Role Role, string Hero, double Stamina, double Armor);
