namespace FellowshipSim.Core.Heroes.Mara.Abilities;

public abstract class Finisher : MaraAbility
{
    protected Finisher(Mara owner, int id, string name) : base(owner, id, name, AbilityCategory.Power)
    {
        BreaksStealth = true;
    }

    protected int PointsSpent { get; private set; }

    public event Action<SimulationContext, EnemyTarget, int>? Finished;

    protected override bool CanCast(SimulationContext ctx, bool explain, out CastRefusal refusal)
    {
        if (Mara.ComboPointsHeld < 1)
        {
            refusal = new(CastRefusalKind.Requirement, explain ? $"{Name} needs a Combo Point" : null);
            return false;
        }
        return base.CanCast(ctx, explain, out refusal);
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        TriggerCooldown(ctx);
        Pay(ctx);
        PointsSpent = Mara.SpendComboPoints(ctx, EnergyCost);
        Strike(ctx, target, PointsSpent);
        Finished?.Invoke(ctx, target, PointsSpent);
    }

    protected abstract void Strike(SimulationContext ctx, EnemyTarget target, int points);

    protected static double ComboPointMultiplier(double damagePerComboPoint, double points) => 1.0 + damagePerComboPoint * points;
}
