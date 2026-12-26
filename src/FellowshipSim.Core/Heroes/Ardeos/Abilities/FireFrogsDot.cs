using FellowshipSim.Core.Overrides;

namespace FellowshipSim.Core.Heroes.Ardeos.Abilities;

public sealed partial class FireFrogsDot : DamageOverTime
{
    public const int EffectId = 1826;
    public const string EffectName = "Fire Frogs";
    public const double PeriodSeconds = 3.0;
    public const double DurationSeconds = 12.0;

    public sealed partial class Tuning : RecordTuning;

    public Tuning Tuned => field ??= Tunings.Of<Tuning>();

    public FireFrogsDot(Ardeos owner) : base(owner, EffectId, EffectName,
        owner.Tunings.Of<Tuning>().PeriodSeconds, owner.Tunings.Of<Tuning>().DurationSeconds, DotStacking.Accumulate)
    {
    }
}
