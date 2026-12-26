namespace FellowshipSim.Core.Heroes.Xavian.Abilities;

public partial class RupturedDawn : XavianAbility
{
    public RupturedDawn(Xavian owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        var tuned = Tunings.Of<Tuning>();
        BaseCoefficient = tuned.DamageStrengthCoefficient;
        SetCooldown(AbilityCooldown);
        IgnoresGcd = true;
        AoeTargetThreshold = tuned.DamageScalingTargetCountThreshold;
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        TriggerCooldown(ctx);
        var enemies = Area(ctx, target);
        DealAoeDamage(ctx, enemies);
        Xavian.RaiseOffensiveAbilityUsed(ctx, this);
    }
}
