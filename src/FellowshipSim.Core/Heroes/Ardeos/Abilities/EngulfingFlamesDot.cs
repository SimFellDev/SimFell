using FellowshipSim.Core.Overrides;

namespace FellowshipSim.Core.Heroes.Ardeos.Abilities;

public sealed partial class EngulfingFlamesDot : DamageOverTime
{
    public const int EffectId = 2325;
    public const string EffectName = "Engulfing Flames";
    public const double Coefficient = 1.8886;
    public const double PeriodSeconds = 1.5;
    public const double DurationSeconds = 9.0;
    public const double CindersOverDuration = 30.0;

    public sealed partial class Tuning : RecordTuning;

    public Tuning Tuned => field ??= Tunings.Of<Tuning>();

    public EngulfingFlamesDot(Ardeos owner) : base(owner, EffectId, EffectName,
        owner.Tunings.Of<Tuning>().PeriodSeconds, owner.Tunings.Of<Tuning>().DurationSeconds, DotStacking.Concurrent)
    {
        var tuned = Tunings.Of<Tuning>();
        BaseCoefficient = Coefficient;
        CindersPerTick = tuned.CindersOverDuration * tuned.PeriodSeconds / tuned.DurationSeconds;
    }
}
