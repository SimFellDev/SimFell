namespace FellowshipSim.Core.Domain;

/// <summary>
/// An effect an ability applies that is not a hit (a stun, a slow, a debuff, a buff): game data effect <see cref="Id"/>.
/// <see cref="Duration"/>, <see cref="Period"/> and <see cref="MaxStacks"/> are null where the record has none.
/// </summary>
public sealed record CreatureAbilityEffect(int Id, string? Name, CreatureEffectTags Tags, double? Duration, double? Period, int? MaxStacks,
    IReadOnlyList<CreatureEffectModifier> Modifiers);
