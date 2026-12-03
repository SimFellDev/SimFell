namespace FellowshipSim.Core.Heroes.Xavian.Abilities;

public partial class RupturedDawn : XavianAbility
{
    public RupturedDawn(Xavian owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        BaseCoefficient = Constants.DamageStrengthCoefficient;
        SetCooldown(AbilityCooldown);
        IgnoresGcd = true;
        AoeTargetThreshold = Constants.DamageScalingTargetCountThreshold;
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        TriggerCooldown(ctx);
        var enemies = Area(ctx, target);
        DealAoeDamage(ctx, enemies);
        Xavian.RaiseOffensiveAbilityUsed(ctx, this);
    }
}
