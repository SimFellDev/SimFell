namespace FellowshipSim.Core.Heroes.Vigour.Abilities;

/// <summary>
/// Ability 997: "Remove all Harmful Magic Effects from target ally." 6 s cooldown, 82 Mana, on the global cooldown. The sim has
/// no harmful magic effect to remove, so a cast spends its Mana and its global cooldown. Combat logs: 293 casts over the 24
/// Vigour slices, whose Mana the log spends (2NwV9b6jdhFnzXJk fight 2 @ 16.1 s: the log's Mana 84 under the engine's before it).
/// </summary>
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
