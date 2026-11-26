namespace FellowshipSim.Core.Domain;

/// <summary>
/// The class of an enemy's hit a tank member's share of the damage is by (<see cref="DamageTakenShares.ClassOf"/>): a
/// physical auto attack, another physical hit, or a magic hit.
/// </summary>
public enum DamageTakenClass
{
    PhysicalAutoAttack,
    Physical,
    Magic,
}
