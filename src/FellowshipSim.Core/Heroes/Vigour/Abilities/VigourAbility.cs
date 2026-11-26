namespace FellowshipSim.Core.Heroes.Vigour.Abilities;

// Each ability lists its game values as constants at the top (IDs and numbers from the game data).

/// <summary>Base for Vigour's abilities: a Mana cost, a Radiant Rune cost, or both.</summary>
public abstract class VigourAbility : Ability
{
    protected VigourAbility(Vigour owner, int id, string name, AbilityCategory category = AbilityCategory.None)
        : base(owner, id, name, category) { }

    protected Vigour Vigour => (Vigour)Owner;

    /// <summary>The ability's Mana cost (0 for none).</summary>
    public double ManaCost { get; protected set; }

    /// <summary>The Mana cost of a cast now: <see cref="ManaCost"/> unless a buff changes it.</summary>
    public virtual double ManaCostNow(SimulationContext ctx) => ManaCost;

    /// <summary>The Radiant Runes a cast now needs (0 for none).</summary>
    public virtual double RuneCostNow(SimulationContext ctx) => 0.0;

    /// <summary>Needs its Mana and its Radiant Runes, then the cooldown.</summary>
    protected override bool CanCast(SimulationContext ctx, bool explain, out string? reason)
    {
        double mana = Vigour.ManaHeld, cost = ManaCostNow(ctx);
        if (mana < cost)
        {
            reason = explain ? $"{Name} needs {cost:0.#} Mana (have {mana:0.#})" : null;
            return false;
        }
        double runes = Vigour.RunesHeld, runeCost = RuneCostNow(ctx);
        if (runes + 1e-9 < runeCost)
        {
            reason = explain ? $"{Name} needs {runeCost:0.#} Radiant Runes (have {runes:0.##})" : null;
            return false;
        }
        return base.CanCast(ctx, explain, out reason);
    }

    /// <summary>Spends the Mana cost of the cast now (a Spirit Refund may give it back).</summary>
    protected void PayMana(SimulationContext ctx)
    {
        double cost = ManaCostNow(ctx);
        if (cost > 0) Vigour.SpendMana(cost, ctx);
    }

    /// <summary>sqrt(T/N) beyond <paramref name="threshold"/> enemies, 1 at or below it.</summary>
    protected static double Falloff(int count, double threshold) =>
        threshold > 0 && count > threshold ? Math.Sqrt(threshold / count) : 1.0;
}
