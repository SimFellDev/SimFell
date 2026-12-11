namespace FellowshipSim.Core.Heroes.Mara.Abilities;

public partial class Kick : MaraAbility
{
    public Kick(Mara owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        SetCooldown(AbilityCooldown);
        IgnoresCooldownRecovery = true;
        IgnoresCooldownReduction = true;
        IgnoresGcd = true;
        Interrupts = true;
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        if (target is { IsCasting: true }) ctx.Interrupt(target);
        TriggerCooldown(ctx);
    }
}
