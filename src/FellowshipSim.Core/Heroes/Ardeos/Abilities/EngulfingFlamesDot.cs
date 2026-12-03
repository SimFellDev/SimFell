namespace FellowshipSim.Core.Heroes.Ardeos.Abilities;

public sealed class EngulfingFlamesDot : DamageOverTime
{
    public const int EffectId = 2325;
    public const string EffectName = "Engulfing Flames";
    public const double Coefficient = 1.8886;
    public const double PeriodSeconds = 1.5;
    public const double DurationSeconds = 9.0;
    public const double CindersOverDuration = 30.0;

    public EngulfingFlamesDot(Ardeos owner) : base(owner, EffectId, EffectName, PeriodSeconds, DurationSeconds, DotStacking.Concurrent)
    {
        BaseCoefficient = Coefficient;
        CindersPerTick = CindersOverDuration * PeriodSeconds / DurationSeconds;
    }
}
