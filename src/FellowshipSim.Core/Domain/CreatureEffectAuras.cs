using System.Collections.Concurrent;

namespace FellowshipSim.Core.Domain;

/// <summary>The aura of a creature ability's effect on a player (<see cref="AuraOf"/>), one per effect ID.</summary>
public static class CreatureEffectAuras
{
    private static readonly ConcurrentDictionary<int, AuraDef?> Auras = new();

    /// <summary>
    /// The aura of <paramref name="effect"/>'s modifiers of a <see cref="StatType"/> attribute, per stack: game data op
    /// <c>Multiplicitive</c> is <see cref="ModifierOp.MultiplyAdditive"/>, <c>MultiplyCompound</c> is
    /// <see cref="ModifierOp.MultiplyCompound"/>, any other <see cref="ModifierOp.Additive"/>. Null for an effect with none.
    /// </summary>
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
