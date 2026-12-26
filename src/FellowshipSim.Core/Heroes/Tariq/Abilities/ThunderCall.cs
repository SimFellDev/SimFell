namespace FellowshipSim.Core.Heroes.Tariq.Abilities;

public partial class ThunderCall : TariqAbility
{
    public const int BuffEffectId = 1772;

    public static readonly AuraDef Buff = AuraDef.Tuned(t => AuraDef.Effect("Thunder Call", BuffEffectId, t.Of<Tuning>().AbilityDuration));

    public ThunderCall(Tariq owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        SetCooldown(AbilityCooldown);
        IgnoresGcd = true;
    }

    protected override bool CanCast(SimulationContext ctx, bool explain, out CastRefusal refusal)
    {
        if (Owner.Auras.HasAura(RagingTempest.Buff, ctx.CurrentTime))
        {
            refusal = new(CastRefusalKind.Requirement, explain ? $"{Name} cannot be cast during Raging Tempest" : null);
            return false;
        }
        return base.CanCast(ctx, explain, out refusal);
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        TriggerCooldown(ctx);
        Owner.Auras.Apply(Buff, ctx.CurrentTime);
    }
}
