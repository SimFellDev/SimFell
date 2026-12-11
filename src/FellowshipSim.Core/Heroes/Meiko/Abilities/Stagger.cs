namespace FellowshipSim.Core.Heroes.Meiko.Abilities;

public partial class Stagger : MeikoAbility
{
    public Stagger(Meiko owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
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
