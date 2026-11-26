namespace FellowshipSim.Core.Domain;

/// <summary>
/// The creature attribute a hit's coefficient multiplies (game data coefficient <c>attribute</c>).
/// <see cref="UserDefined"/> is a <c>CRUserDefinedHealCalculation</c>: a heal of a share of the target's maximum health.
/// </summary>
public enum CreatureAttribute
{
    Strength,
    Agility,
    Intellect,
    PrimaryAttribute,
    UserDefined,
}
