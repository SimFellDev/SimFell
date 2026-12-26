namespace FellowshipSim.Core.Heroes.Meiko.Abilities;

public partial class Attack : MeikoAbility
{
    public Attack(Meiko owner) : base(owner, AbilityId, AbilityName)
    {
        var tuned = Tunings.Of<Tuning>();
        BaseCoefficient = tuned.AgilityCoefficient;
        SetCooldown(tuned.SwingTimer, scalesWithHaste: true);
        IgnoresCooldownRecovery = true;
        IgnoresCooldownReduction = true;
        IsAutoAttack = true;
        IgnoresGcd = true;
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        TriggerCooldown(ctx);
        if (target is not { IsSleeping: false }) return;
        DealDamage(ctx, target);
        Owner.Auras.Apply(Serenity.Stacks, ctx.CurrentTime);
    }
}
