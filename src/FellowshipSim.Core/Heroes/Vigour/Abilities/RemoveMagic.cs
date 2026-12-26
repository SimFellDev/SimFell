namespace FellowshipSim.Core.Heroes.Vigour.Abilities;

public partial class RemoveMagic : VigourAbility
{
    public RemoveMagic(Vigour owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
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
        PayMana(ctx);
    }
}
