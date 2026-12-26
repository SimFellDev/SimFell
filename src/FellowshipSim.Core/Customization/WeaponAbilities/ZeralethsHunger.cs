namespace FellowshipSim.Core.Customization.WeaponAbilities;

public partial class ZeralethsHunger : Ability
{
    public ZeralethsHunger(Hero owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        var tuned = Tunings.Of<Tuning>();
        TargetedOffensive = true;
        BaseCoefficient = tuned.PrimaryAttributeCoefficient;
        CastTime = SimTime.FromSeconds(AbilityCastTime);
        SetCooldown(AbilityCooldown);
        SetChannel(tuned.AbilityChannelTime, tuned.AbilityChannelTick);
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target) => TriggerCooldown(ctx);

    public override void OnChannelTick(SimulationContext ctx, EnemyTarget target, double fraction)
    {
        if (!target.IsSleeping) DealDamage(ctx, target, damageMultiplier: fraction);
    }
}
