using FellowshipSim.Core.Overrides;

namespace FellowshipSim.Core.Heroes.Ardeos.Abilities;

public sealed partial class FireBallDot : DamageOverTime
{
    public const int EffectId = 2293;
    public const string EffectName = "Fire Ball";
    public const double PeriodSeconds = 2.0;
    public const double DurationSeconds = 12.0;
    public const double CindersPerTickGenerated = 2.0;

    public sealed partial class Tuning : RecordTuning;

    public Tuning Tuned => field ??= Tunings.Of<Tuning>();

    public FireBallDot(Ardeos owner) : base(owner, EffectId, EffectName,
        owner.Tunings.Of<Tuning>().PeriodSeconds, owner.Tunings.Of<Tuning>().DurationSeconds, DotStacking.Accumulate)
    {
        CindersPerTick = Tunings.Of<Tuning>().CindersPerTickGenerated;
    }
}
