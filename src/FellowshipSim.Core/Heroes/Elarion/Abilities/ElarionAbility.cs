namespace FellowshipSim.Core.Heroes.Elarion.Abilities;

public abstract class ElarionAbility : Ability
{
    protected ElarionAbility(Elarion owner, int id, string name, AbilityCategory category = AbilityCategory.None)
        : base(owner, id, name, category) { }

    protected Elarion Elarion => (Elarion)Owner;

    public double FocusCost { get; protected set; }

    public virtual double CostAt(SimTime now) => FocusCost * Elarion.FocusCostMultiplier(now);

    protected override bool CanCast(SimulationContext ctx, bool explain, out CastRefusal refusal)
    {
        var cost = CostAt(ctx.CurrentTime);
        if (cost > 0)
        {
            var focus = Elarion.FocusAt(ctx.CurrentTime);
            if (focus < cost)
            {
                refusal = new(CastRefusalKind.Requirement, explain ? $"{Name} needs {cost:0.#} Focus (have {focus:0.#})" : null);
                return false;
            }
        }
        return base.CanCast(ctx, explain, out refusal);
    }

    protected void Pay(SimulationContext ctx, double cost)
    {
        if (cost > 0) Elarion.SpendFocus(cost, ctx);
    }

    protected CastBonuses CastBonuses => new(CastDamageMultiplier, CurrentCast?.CritChance ?? 0.0);

    public virtual void ResetState() { }
}
