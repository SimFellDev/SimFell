namespace FellowshipSim.Core.Heroes.Sylvie.Abilities;

public partial class IronleafWard : SylvieAbility
{
    public const int BuffEffectId = 1484;

    public static readonly AuraDef Buff = AuraDef.Effect(AbilityName, BuffEffectId, AbilityDuration,
        modifiers: StatModifier.More(StatType.IncomingDamageMultiplier, Constants.DamageMultiplier));

    public event Action<SimulationContext, PartyMember>? Warded;

    public IronleafWard(Sylvie owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        ManaCost = AbilityCost;
        SetCooldown(AbilityCooldown);
        UsableDuringGcd = true;
        IgnoresGcd = true;
        TargetKind = AbilityTargetKind.LivingMember;
    }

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
