namespace FellowshipSim.Core.Heroes.Sylvie.Abilities;

/// <summary>
/// Ability 116: "Target ally takes 20% reduced damage for 12 seconds. Can be used during Global Cooldown." 60 s, 63 Mana. The
/// buff is effect 1484 (IncomingDamageMultiplier MultiplyCompound 0.8, 12 s) on the target.
/// </summary>
public partial class IronleafWard : SylvieAbility
{
    public const int BuffEffectId = 1484;

    public static readonly AuraDef Buff = AuraDef.Effect(AbilityName, BuffEffectId, AbilityDuration,
        modifiers: StatModifier.More(StatType.IncomingDamageMultiplier, Constants.DamageMultiplier));

    /// <summary>Raised with the warded member (Natural Protector, Unrelenting Thicket).</summary>
    public event Action<SimulationContext, PartyMember>? Warded;

    public IronleafWard(Sylvie owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        ManaCost = AbilityCost;
        SetCooldown(AbilityCooldown);
        UsableDuringGcd = true;
        IgnoresGcd = true;
        TargetKind = AbilityTargetKind.LivingMember;
    }

    /// <summary>Two charges and Haste on the cooldown (Unrelenting Thicket).</summary>
    public void WithCharges(int charges)
    {
        SetCooldown(AbilityCooldown, charges);
        ChargesRechargeWithHaste = true;
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        PayMana(ctx);
        TriggerCooldown(ctx);
        var member = CastTargetMember(ctx);
        member.Actor.Auras.Apply(Buff, ctx.CurrentTime);
        Warded?.Invoke(ctx, member);
    }
}
