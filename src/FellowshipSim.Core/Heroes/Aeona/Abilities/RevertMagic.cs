namespace FellowshipSim.Core.Heroes.Aeona.Abilities;

public partial class RevertMagic : AeonaAbility
{
    public RevertMagic(Aeona owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        SetCooldown(AbilityCooldown);
        IgnoresCooldownRecovery = true;
        IgnoresCooldownReduction = true;
        ManaCost = Tunings.Of<Tuning>().AbilityCost;
        TargetKind = AbilityTargetKind.LivingMember;
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        TriggerCooldown(ctx);
        PayCosts(ctx);
    }
}
