using System.Collections.Concurrent;

namespace FellowshipSim.Core.Domain;

public static class CreatureEffectAuras
{
    private static readonly ConcurrentDictionary<int, AuraDef?> Auras = new();

    public static AuraDef? AuraOf(CreatureAbilityEffect effect) => Auras.GetOrAdd(effect.Id, _ =>
    {
        var modifiers = new List<StatModifier>();
        foreach (var m in effect.Modifiers)
        {
            if (!Enum.TryParse<StatType>(m.Attribute, out var type)) continue;
            var op = m.Operation switch
            {
                "Multiplicitive" => ModifierOp.MultiplyAdditive,
                "MultiplyCompound" => ModifierOp.MultiplyCompound,
                _ => ModifierOp.Additive,
            };
            modifiers.Add(new StatModifier(type, m.Value, op));
        }
        return modifiers.Count == 0 ? null
            : AuraDef.Effect(effect.Name ?? $"Effect {effect.Id}", effect.Id, effect.Duration ?? 0, Math.Max(1, effect.MaxStacks ?? 1), [.. modifiers]);
    });
}
