namespace FellowshipSim.Core.Heroes.Meiko.Abilities;

public partial class WindKick : ComboBuilder
{
    public WindKick(Meiko owner) : base(owner, AbilityId, AbilityName, Technique.Kick)
    {
        TargetedOffensive = true;
        BaseCoefficient = Constants.AgilityCoefficient;
        AoeTargetThreshold = Constants.TargetThresholdForDamageScale;
    }

    protected override void Strike(SimulationContext ctx, EnemyTarget target)
    {
        DealAoeDamage(ctx, ctx.ActiveEnemies.Count == 0 ? [target] : ctx.ActiveEnemies);
    }
}
