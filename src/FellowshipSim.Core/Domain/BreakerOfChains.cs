namespace FellowshipSim.Core.Domain;

public static class BreakerOfChains
{
    public const int EffectId = 2122;
    public const string CreatureName = "Slavebind Totem";
    internal static readonly TallyName CreatureTallyName = TallyName.Of(CreatureName);
    public const double BuffSeconds = 12.0;
    public const double CooldownRecovery = 1.3;

    public static readonly AuraDef Buff = AuraDef.Effect("Breaker of Chains", EffectId, BuffSeconds,
        modifiers: StatModifier.Increased(StatType.CooldownRecovery, CooldownRecovery));
}
