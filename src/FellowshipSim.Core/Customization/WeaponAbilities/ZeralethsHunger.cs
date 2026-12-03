namespace FellowshipSim.Core.Customization.WeaponAbilities;

public partial class ZeralethsHunger : Ability
{
    public ZeralethsHunger(Hero owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        TargetedOffensive = true;
        BaseCoefficient = Constants.PrimaryAttributeCoefficient;
        CastTime = SimTime.FromSeconds(AbilityCastTime);
        SetCooldown(AbilityCooldown);
        SetChannel(AbilityChannelTime, AbilityChannelTick);
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target) => TriggerCooldown(ctx);

    public override void OnChannelTick(SimulationContext ctx, EnemyTarget target, double fraction)
    {
        if (!target.IsSleeping) DealDamage(ctx, target, damageMultiplier: fraction);
    }
}
