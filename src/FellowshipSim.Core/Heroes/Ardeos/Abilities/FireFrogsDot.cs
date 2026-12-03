namespace FellowshipSim.Core.Heroes.Ardeos.Abilities;

public sealed class FireFrogsDot : DamageOverTime
{
    public const int EffectId = 1826;
    public const string EffectName = "Fire Frogs";
    public const double PeriodSeconds = 3.0;
    public const double DurationSeconds = 12.0;

    public FireFrogsDot(Ardeos owner) : base(owner, EffectId, EffectName, PeriodSeconds, DurationSeconds, DotStacking.Accumulate)
    {
        TicksCanCrit = false;
    }
}
