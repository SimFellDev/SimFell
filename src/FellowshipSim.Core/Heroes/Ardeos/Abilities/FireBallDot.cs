namespace FellowshipSim.Core.Heroes.Ardeos.Abilities;

public sealed class FireBallDot : DamageOverTime
{
    public const int EffectId = 2293;
    public const string EffectName = "Fire Ball";
    public const double PeriodSeconds = 2.0;
    public const double DurationSeconds = 12.0;
    public const double CindersPerTickGenerated = 2.0;

    public FireBallDot(Ardeos owner) : base(owner, EffectId, EffectName, PeriodSeconds, DurationSeconds, DotStacking.Accumulate)
    {
        TicksCanCrit = false;
        CindersPerTick = CindersPerTickGenerated;
    }
}
