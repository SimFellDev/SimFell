namespace FellowshipSim.Core.Heroes.Aeona.Abilities;

public static class ConvergingTimelines
{
    public const int EffectId = 3266;
    public const double Seconds = 0.5;
    public const double CooldownRecoveryMultiplier = 2.0;

    public static readonly AuraDef Buff = AuraDef.Effect("Converging Timelines", EffectId, Seconds,
        modifiers: StatModifier.Increased(StatType.CooldownRecovery, CooldownRecoveryMultiplier));
}
