namespace FellowshipSim.Core.Heroes.Aeona.Abilities;

/// <summary>
/// Converging Timelines (ability 2311, effect 3266 <c>GE_Lisa_Spender_CooldownAcceleration_SelfBuff</c>): "Each time you cast
/// Amend Fate, Oblivion or Restore Continuity you gain +100% Cooldown Acceleration for 0.5 seconds." CooldownRecovery
/// Multiplicitive x2 (row <c>Lisa.Spender.CooldownAcceleration.CooldownRecoveryMultiplier</c>) for 0.5 s, one stack, a second
/// spender in the window refreshing it to 0.5 s (game data: AggregateBySource, 1 stack, no refresh policy override). Combat
/// logs (PFtrX9RZJxmv1QfT fight 2): 531 applications and 427 refreshes of 1003266 at 532 spenders.
/// </summary>
public static class ConvergingTimelines
{
    public const int EffectId = 3266;
    public const double Seconds = 0.5;
    public const double CooldownRecoveryMultiplier = 2.0;

    public static readonly AuraDef Buff = AuraDef.Effect("Converging Timelines", EffectId, Seconds,
        modifiers: StatModifier.Increased(StatType.CooldownRecovery, CooldownRecoveryMultiplier));
}
