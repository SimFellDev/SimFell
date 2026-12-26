namespace FellowshipSim.Core.Heroes.Sylvie.Abilities;

public partial class CureAilment : SylvieAbility
{
    public CureAilment(Sylvie owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        ManaCost = Tunings.Of<Tuning>().AbilityCost;
        SetCooldown(AbilityCooldown);
        IgnoresCooldownRecovery = true;
        IgnoresCooldownReduction = true;
        TargetKind = AbilityTargetKind.LivingMember;
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        PayMana(ctx);
        TriggerCooldown(ctx);
    }
}
