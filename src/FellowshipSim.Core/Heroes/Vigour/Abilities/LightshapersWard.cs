namespace FellowshipSim.Core.Heroes.Vigour.Abilities;

/// <summary>
/// Ability 111: "Target ally takes 20% reduced damage for 12 seconds. Can be used during Global Cooldown." Cooldown 60 s,
/// 63 Mana.
/// </summary>
public partial class LightshapersWard : VigourAbility
{
    /// <summary>Effect 1342 "Lightshaper's Ward": damage taken × 0.8 (tuning <c>ReducedIncomingDamageScale</c>) for 12 seconds.</summary>
    public const int BuffEffectId = 1342;
    public static readonly AuraDef Buff = AuraDef.Effect(AbilityName, BuffEffectId, AbilityDuration,
        modifiers: StatModifier.More(StatType.IncomingDamageMultiplier, Constants.ReducedIncomingDamageScale));

    public LightshapersWard(Vigour owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        SetCooldown(AbilityCooldown);
        ManaCost = AbilityCost;
        IgnoresGcd = true;
        TargetKind = AbilityTargetKind.LivingMember;
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        TriggerCooldown(ctx);
        PayMana(ctx);
        var member = CastTargetMember(ctx);
        if (!member.Health.IsDead) member.Actor.Auras.Apply(Buff, ctx.CurrentTime);
    }
}
