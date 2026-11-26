namespace FellowshipSim.Core.Domain;

/// <summary>A modifier of an effect an ability applies (game data <c>modifiers[]</c>): the attribute, the operation as the game data names it, and the value.</summary>
public sealed record CreatureEffectModifier(string Attribute, string? Operation, double Value);
