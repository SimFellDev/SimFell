namespace FellowshipSim.Core.Heroes.Tariq.Abilities;

public partial class FocusedWrath : TariqAbility
{
    public const int BuffEffectId = 1769;

    public static readonly AuraDef Buff = AuraDef.Tuned(t => AuraDef.Effect("Focused Wrath", BuffEffectId,
        t.Of<Tuning>().AbilityDuration, t.Of<Tuning>().MaxStacksLimit));

    public FocusedWrath(Tariq owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        SetCooldown(AbilityCooldown);
        IgnoresGcd = true;
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        TriggerCooldown(ctx);
        if (Tuned.NumOfStacks > 0) Owner.Auras.Apply(Buff, ctx.CurrentTime, stacks: Tuned.NumOfStacks);
    }

    public double Cost(double baseCost, SimTime now) =>
        Owner.Auras.HasAura(Buff, now) ? baseCost * Tuned.CostReduction : baseCost;

    public double Spend(double baseCost, SimulationContext ctx)
    {
        var focused = Owner.Auras.HasAura(Buff, ctx.CurrentTime);
        Tariq.SpendFury(focused ? baseCost * Tuned.CostReduction : baseCost, ctx);
        if (!focused) return 1.0;
        Owner.Auras.ConsumeStack(Buff, ctx.CurrentTime);
        return Tuned.DamageIncrease;
    }
}
