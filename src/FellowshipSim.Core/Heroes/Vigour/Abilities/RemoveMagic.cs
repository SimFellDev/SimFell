namespace FellowshipSim.Core.Heroes.Vigour.Abilities;

public partial class RemoveMagic : VigourAbility
{
    public RemoveMagic(Vigour owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        SetCooldown(AbilityCooldown);
        ManaCost = AbilityCost;
        TargetKind = AbilityTargetKind.LivingMember;
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        TriggerCooldown(ctx);
        PayMana(ctx);
    }
}
