namespace FellowshipSim.Core.Heroes.Elarion.Abilities;

public abstract class ElarionAbility : Ability
{
    protected ElarionAbility(Elarion owner, int id, string name, AbilityCategory category = AbilityCategory.None)
        : base(owner, id, name, category) { }

    protected Elarion Elarion => (Elarion)Owner;

    public double FocusCost { get; protected set; }

    public virtual double CostAt(SimTime now) => FocusCost * Elarion.FocusCostMultiplier(now);

    protected override bool CanCast(SimulationContext ctx, bool explain, out string? reason)
    {
        double cost = CostAt(ctx.CurrentTime);
        if (cost > 0)
        {
            double focus = Elarion.FocusAt(ctx.CurrentTime);
            if (focus < cost)
            {
                reason = explain ? $"{Name} needs {cost:0.#} Focus (have {focus:0.#})" : null;
                return false;
            }
        }
        return base.CanCast(ctx, explain, out reason);
    }

    protected void Pay(SimulationContext ctx, double cost)
    {
        if (cost > 0) Elarion.SpendFocus(cost, ctx);
    }

    protected (double Damage, double Crit) CastBonuses => (CastDamageMultiplier, CurrentCast?.CritChance ?? 0.0);

    public virtual void ResetState() { }
}
