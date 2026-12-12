using System.Collections.Concurrent;

namespace FellowshipSim.Core.Domain;

public static class CreatureEffectAuras
{
    public const string MultiplicitiveOperation = "Multiplicitive";

    public const string MultiplyCompoundOperation = "MultiplyCompound";

    private static readonly ConcurrentDictionary<int, AuraDef?> Auras = new();

    public static AuraDef? AuraOf(CreatureAbilityEffect effect) => Auras.GetOrAdd(effect.Id, _ =>
    {
        var modifiers = new List<StatModifier>();
        foreach (var modifier in effect.Modifiers)
        {
            if (!Enum.TryParse<StatType>(modifier.Attribute, out var type)) continue;
            var modifierOperation = modifier.Operation switch
            {
                MultiplicitiveOperation => ModifierOp.MultiplyAdditive,
                MultiplyCompoundOperation => ModifierOp.MultiplyCompound,
                _ => ModifierOp.Additive,
            };
            modifiers.Add(new StatModifier(type, modifier.Value, modifierOperation));
        }
        return modifiers.Count == 0 ? null
            : AuraDef.Effect(effect.Name ?? $"Effect {effect.Id}", effect.Id, effect.Duration ?? 0, Math.Max(1, effect.MaxStacks ?? 1), [.. modifiers]);
    });
}
