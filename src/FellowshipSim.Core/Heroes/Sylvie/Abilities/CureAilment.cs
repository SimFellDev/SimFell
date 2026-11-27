namespace FellowshipSim.Core.Heroes.Sylvie.Abilities;

/// <summary>
/// Ability 1054: "Remove all Harmful Magic Effects from target ally." 6 s, 82 Mana. The engine has no dispellable effect on
/// a member, so the cast spends its Mana and its cooldown alone.
/// </summary>
public partial class CureAilment : SylvieAbility
{
    public CureAilment(Sylvie owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        ManaCost = AbilityCost;
        SetCooldown(AbilityCooldown);
        TargetKind = AbilityTargetKind.LivingMember;
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        PayMana(ctx);
        TriggerCooldown(ctx);
    }
}
