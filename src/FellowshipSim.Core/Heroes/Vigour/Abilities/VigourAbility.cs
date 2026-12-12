namespace FellowshipSim.Core.Heroes.Vigour.Abilities;

public abstract class VigourAbility : Ability
{
    protected VigourAbility(Vigour owner, int id, string name, AbilityCategory category = AbilityCategory.None)
        : base(owner, id, name, category) { }

    protected Vigour Vigour => (Vigour)Owner;

    public double ManaCost { get; protected set; }

    public virtual double ManaCostNow(SimulationContext ctx) => ManaCost;

    public virtual double RuneCostNow(SimulationContext ctx) => 0.0;

    protected override bool CanCast(SimulationContext ctx, bool explain, out CastRefusal refusal)
    {
        var mana = Vigour.ManaHeld;
        var cost = ManaCostNow(ctx);
        if (mana < cost)
        {
            refusal = new(CastRefusalKind.Requirement, explain ? $"{Name} needs {cost:0.#} Mana (have {mana:0.#})" : null);
            return false;
        }
        var runes = Vigour.RunesHeld;
        var runeCost = RuneCostNow(ctx);
        if (runes + Tolerance.Comparison < runeCost)
        {
            refusal = new(CastRefusalKind.Requirement, explain ? $"{Name} needs {runeCost:0.#} Radiant Runes (have {runes:0.##})" : null);
            return false;
        }
        return base.CanCast(ctx, explain, out refusal);
    }

    protected void PayMana(SimulationContext ctx)
    {
        var cost = ManaCostNow(ctx);
        if (cost > 0) Vigour.SpendMana(cost, ctx);
    }

    protected static double Falloff(int count, double threshold) =>
        threshold > 0 && count > threshold ? Math.Sqrt(threshold / count) : 1.0;
}
