namespace FellowshipSim.Core.Heroes.Ardeos.Abilities;

public sealed class IncinerateDot : DamageOverTime
{
    public const int EffectId = 1829;
    public const string EffectName = "Incinerate";
    public const double Coefficient = 0.3895;
    public const double PeriodSeconds = 3.0;
    public const double DurationSeconds = 12.0;
    public const double DamagePerExtraStack = 0.30;
    public const int StackLimit = 50;

    public IncinerateDot(Ardeos owner) : base(owner, EffectId, EffectName, PeriodSeconds, DurationSeconds, DotStacking.Stacking)
    {
        BaseCoefficient = Coefficient;
        MaxStacks = StackLimit;
    }

    public override double StackMultiplier(DotInstance dot) => 1.0 + DamagePerExtraStack * (dot.Stacks - 1);
}
