namespace FellowshipSim.Core.Domain;

public sealed record CreatureAbilityEffect(int Id, string? Name, CreatureEffectTags Tags, double? Duration, double? Period, int? MaxStacks,
    IReadOnlyList<CreatureEffectModifier> Modifiers);
