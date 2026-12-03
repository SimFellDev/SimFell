namespace FellowshipSim.Core.Heroes.Mara.Abilities;

public partial class HemorrhagingStrike : Finisher
{
    public const double Coefficient = 2.8665;

    public event Action<SimulationContext, EnemyTarget, int>? Struck;

    public HemorrhagingStrike(Mara owner) : base(owner, AbilityId, AbilityName)
    {
        TargetedOffensive = true;
        BaseCoefficient = Coefficient;
        EnergyCost = AbilityCost;
    }

    public static double BleedSeconds(int points) => Hemorrhage.BaseDurationSeconds + Constants.DurationIncreasePerComboPoint * points;

    protected override void Strike(SimulationContext ctx, EnemyTarget target, int points)
    {
        DealDamage(ctx, target);
        Struck?.Invoke(ctx, target, points);
        Mara.Hemorrhage.ApplyFromStrike(ctx, target, BleedSeconds(points));
    }
}
