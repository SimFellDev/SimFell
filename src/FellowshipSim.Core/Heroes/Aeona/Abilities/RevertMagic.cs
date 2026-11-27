namespace FellowshipSim.Core.Heroes.Aeona.Abilities;

/// <summary>
/// Ability 1879: "Remove all Harmful Magic Effects from target ally." 6 s cooldown, 82 Mana. The engine has no dispellable
/// effect on a member: the cast spends its Mana and sets its cooldown.
/// </summary>
public partial class RevertMagic : AeonaAbility
{
    public RevertMagic(Aeona owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        SetCooldown(AbilityCooldown);
        ManaCost = AbilityCost;
        TargetKind = AbilityTargetKind.LivingMember;
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        TriggerCooldown(ctx);
        PayCosts(ctx);
    }
}
