namespace FellowshipSim.Core.Heroes.Xavian.Abilities;

public partial class Interrupt : XavianAbility
{
    public Interrupt(Xavian owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        SetCooldown(AbilityCooldown);
        IgnoresCooldownRecovery = true;
        IgnoresCooldownReduction = true;
        IgnoresGcd = true;
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        TriggerCooldown(ctx);
        if (target is { IsCasting: true }) ctx.Interrupt(target);
    }
}
