namespace FellowshipSim.Core.Heroes.Gunde.Abilities;

public partial class ReaversEdge : GundeAbility
{

    public ReaversEdge(Gunde owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        var tuned = Tunings.Of<Tuning>();
        BaseCoefficient = tuned.DamageStrengthCoefficient;
        SetCooldown(AbilityCooldown, scalesWithHaste: true);
        AoeTargetThreshold = tuned.DamageScalingTargetCountThreshold;
        RendShare = tuned.PerTargetAccumulatedBleedDamageToDotScaler;
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        TriggerCooldown(ctx);
        RendingPulse(ctx, BeginRend(ctx), AreaTargets(ctx, target));
    }
}
