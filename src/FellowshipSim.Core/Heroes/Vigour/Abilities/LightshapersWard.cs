namespace FellowshipSim.Core.Heroes.Vigour.Abilities;

public partial class LightshapersWard : VigourAbility
{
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
