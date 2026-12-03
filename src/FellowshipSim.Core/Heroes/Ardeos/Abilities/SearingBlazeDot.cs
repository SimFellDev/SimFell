namespace FellowshipSim.Core.Heroes.Ardeos.Abilities;

public sealed class SearingBlazeDot : DamageOverTime
{
    public const int EffectId = 1820;
    public const string EffectName = "Searing Blaze";
    public const double Coefficient = 0.64695;
    public const double PeriodSeconds = 2.0;
    public const double DurationSeconds = 30.0;
    public const double RefreshCarryover = 0.3;
    public const double CindersOverDuration = 15.0;

    public SearingBlazeDot(Ardeos owner) : base(owner, EffectId, EffectName, PeriodSeconds, DurationSeconds, DotStacking.Refresh)
    {
        BaseCoefficient = Coefficient;
        RefreshCarryoverFraction = RefreshCarryover;
        CindersPerTick = CindersOverDuration * PeriodSeconds / DurationSeconds;
    }

    public double DamagePerTickDealt { get; set; }
    public int MaxTicksCounted { get; set; }

    public override double StackMultiplier(DotInstance dot) => 1.0 + DamagePerTickDealt * Math.Min(dot.Ticks, MaxTicksCounted);
}
