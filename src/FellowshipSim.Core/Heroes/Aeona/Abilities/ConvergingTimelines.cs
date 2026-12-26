using FellowshipSim.Core.Overrides;

namespace FellowshipSim.Core.Heroes.Aeona.Abilities;

public static partial class ConvergingTimelines
{
    public const int EffectId = 3266;
    public const double Seconds = 0.5;
    public const double CooldownRecoveryMultiplier = 2.0;

    public sealed partial class Tuning : RecordTuning;

    public static readonly AuraDef Buff = AuraDef.Tuned(t => AuraDef.Effect("Converging Timelines", EffectId, t.Of<Tuning>().Seconds,
        modifiers: StatModifier.Increased(StatType.CooldownRecovery, t.Of<Tuning>().CooldownRecoveryMultiplier)));
}
