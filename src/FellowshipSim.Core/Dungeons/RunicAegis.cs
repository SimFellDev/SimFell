using FellowshipSim.Core.Domain;

namespace FellowshipSim.Core.Dungeons;

public static class RunicAegis
{
    public const int EffectId = 3033;

    public const int HymnAbilityId = 2177;

    public const double HymnDamageTakenFactor = 0.01;

    public static readonly AuraDef Aura = AuraDef.Effect("Runic Aegis", EffectId);

    public static double FactorOn(int abilityId) => abilityId == HymnAbilityId ? HymnDamageTakenFactor : 1.0;
}
