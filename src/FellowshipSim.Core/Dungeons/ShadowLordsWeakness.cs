using FellowshipSim.Core.Domain;

namespace FellowshipSim.Core.Dungeons;

public static class ShadowLordsWeakness
{
    public const int EffectId = 2219;

    public const int AuraAbilityId = 1530;

    public static double IncomingDamagePerStack { get; } = EmissaryOfTheShadowLordGameCreature.Abilities
        .SelectMany(s => s.Applies).First(e => e.Id == EffectId).Modifiers.Single().Value;

    public static readonly AuraDef Aura = AuraDef.Effect("Shadow Lord's Weakness", EffectId, maxStacks: 30);

    public static double FactorOn(int abilityId, int stacks) =>
        abilityId == AuraAbilityId && stacks > 0 ? 1.0 + (IncomingDamagePerStack - 1.0) * stacks : 1.0;
}
