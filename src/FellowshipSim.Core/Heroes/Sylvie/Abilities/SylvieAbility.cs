namespace FellowshipSim.Core.Heroes.Sylvie.Abilities;

// Each ability lists its game values as constants at the top (IDs and numbers from the game data).

/// <summary>Base for Sylvie's abilities: a Mana cost, cut by the Blue Flutterfly on Sylvie and by talents.</summary>
public abstract class SylvieAbility : Ability
{
    protected SylvieAbility(Sylvie owner, int id, string name, AbilityCategory category = AbilityCategory.None)
        : base(owner, id, name, category) { }

    protected Sylvie Sylvie => (Sylvie)Owner;

    /// <summary>The ability's Mana cost before its factors (0 for none).</summary>
    public double ManaCost { get; protected set; }

    /// <summary>The Mana a cast costs now (<see cref="Sylvie.ManaCostOf"/>).</summary>
    public virtual double ManaCostNow(SimTime now) => Sylvie.ManaCostOf(this, ManaCost, now);

    /// <summary>Needs the Mana of <see cref="ManaCostNow"/>, then the cooldown.</summary>
    protected override bool CanCast(SimulationContext ctx, bool explain, out string? reason)
    {
        double cost = ManaCostNow(ctx.CurrentTime);
        double mana = Sylvie.ManaHeld;
        if (mana < cost)
        {
            reason = explain ? $"{Name} needs {cost:0.#} Mana (have {mana:0.#})" : null;
            return false;
        }
        return base.CanCast(ctx, explain, out reason);
    }

    /// <summary>Spends the Mana of <see cref="ManaCostNow"/> (a Spirit Refund may give it back).</summary>
    protected void PayMana(SimulationContext ctx)
    {
        double cost = ManaCostNow(ctx.CurrentTime);
        if (cost > 0) Sylvie.SpendMana(cost, ctx);
    }

    /// <summary>A heal that counts as Flutterfly Healing: times <see cref="Sylvie.FlutterflyHealing"/>, then raised as one.</summary>
    protected HealingDone FlutterflyHeal(SimulationContext ctx, PartyMember member, double coefficient, bool periodic, int logId)
    {
        var done = Heal(ctx, member, coefficient * Sylvie.FlutterflyHealing(member, ctx.CurrentTime), periodic, logId);
        if (done.Raw > 0) Sylvie.RaiseFlutterflyHealed(ctx, member, done);
        return done;
    }
}
