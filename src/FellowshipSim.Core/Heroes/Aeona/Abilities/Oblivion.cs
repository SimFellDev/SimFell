namespace FellowshipSim.Core.Heroes.Aeona.Abilities;

public partial class Oblivion : AeonaAbility
{
    public event Action<SimulationContext, EnemyTarget, double>? Landed;

    public Oblivion(Aeona owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        TargetedOffensive = true;
        BaseCoefficient = Constants.IntellectCoefficient;
        ChronaCost = Math.Round(Aeona.HeroMaxResources * Constants.ResourceCostInPercentage);
        Dealt += (ctx, target, dealt, _) =>
        {
            Aeona.MassRelay(ctx, this, dealt, Constants.DamageToHealModifier);
            Landed?.Invoke(ctx, target, dealt);
        };
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        PayCosts(ctx);
        if (target is { IsSleeping: false }) DealReported(ctx, target);
    }
}
