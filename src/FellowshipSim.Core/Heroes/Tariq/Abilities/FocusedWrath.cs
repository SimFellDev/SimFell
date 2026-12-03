namespace FellowshipSim.Core.Heroes.Tariq.Abilities;

public partial class FocusedWrath : TariqAbility
{
    public const int BuffEffectId = 1769;

    public static readonly AuraDef Buff = AuraDef.Effect("Focused Wrath", BuffEffectId, AbilityDuration, Constants.MaxStacksLimit);

    public FocusedWrath(Tariq owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        SetCooldown(AbilityCooldown);
        IgnoresGcd = true;
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        TriggerCooldown(ctx);
        Owner.Auras.Apply(Buff, ctx.CurrentTime, stacks: Constants.NumOfStacks);
    }

    public static double Cost(Tariq hero, double baseCost, SimTime now) =>
        hero.Auras.HasAura(Buff, now) ? baseCost * Constants.CostReduction : baseCost;

    public static double Spend(Tariq hero, double baseCost, SimulationContext ctx)
    {
        bool focused = hero.Auras.HasAura(Buff, ctx.CurrentTime);
        hero.SpendFury(focused ? baseCost * Constants.CostReduction : baseCost, ctx);
        if (!focused) return 1.0;
        hero.Auras.ConsumeStack(Buff, ctx.CurrentTime);
        return Constants.DamageIncrease;
    }
}
