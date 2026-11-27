using FellowshipSim.Core.Domain;

namespace FellowshipSim.Core.Dungeons;

/// <summary>
/// Shadow Lord's Weakness (effect 2219, <c>GE_DungeonModifier_ShadowLord_TickingAoE_Debuff</c>): each pulse of the Emissary
/// of the Shadow Lord's aura (ability 1530, its damage effect 2220) puts a stack on each player it hits, 30 stacks at most,
/// 20 s. Its one modifier is IncomingDamageMultiplier Multiplicitive 1.05 a stack with the source tag requirement
/// <c>CustomAssetTag.DungeonModifiers.ShadowLord.TickingAoeDamageEffect</c>, an asset tag of effect 2220 alone: the debuff
/// raises the aura's pulses and no other hit. A replay follows the log's stacks (<c>PartyBuffs</c>) and multiplies the
/// pulses' hits by <see cref="FactorOn"/>.
/// </summary>
public static class ShadowLordsWeakness
{
    public const int EffectId = 2219;

    /// <summary>The log ID of the aura's pulses: ability 1530 Shadow Lord's Aura (the hit is effect 2220).</summary>
    public const int AuraAbilityId = 1530;

    /// <summary>
    /// The modifier a stack: effect 2219's in the generated <see cref="EmissaryOfTheShadowLordGameCreature"/>, row
    /// <c>Shadowlord.TickingAoE.Debuff.IncomingAoEDamagePerStack</c> 1.05. Stacks add (1 + 0.05 × n), the Multiplicitive
    /// stacking of the codex's 30-stack value 2.5. Logs: Helena's 71 hits of 1530 read the log's at a median of 0.784 without
    /// the term and 1.000 with it, at the log's stacks (1p7AXmHfwV9CYMxR fight 30, XQHxvNmwRp8TcMJG fight 3).
    /// </summary>
    public static double IncomingDamagePerStack { get; } = EmissaryOfTheShadowLordGameCreature.Abilities
        .SelectMany(s => s.Applies).First(e => e.Id == EffectId).Modifiers.Single().Value;

    /// <summary>The aura on a player, with no modifier: its term is on the aura's pulses alone (<see cref="FactorOn"/>).</summary>
    public static readonly AuraDef Aura = AuraDef.Effect("Shadow Lord's Weakness", EffectId, maxStacks: 30);

    /// <summary>The factor on a hit of log ID <paramref name="abilityId"/> on a player with <paramref name="stacks"/> stacks.</summary>
    public static double FactorOn(int abilityId, int stacks) =>
        abilityId == AuraAbilityId && stacks > 0 ? 1.0 + (IncomingDamagePerStack - 1.0) * stacks : 1.0;
}
