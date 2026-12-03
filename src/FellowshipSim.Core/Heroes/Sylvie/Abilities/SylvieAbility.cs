namespace FellowshipSim.Core.Heroes.Sylvie.Abilities;

public abstract class SylvieAbility : Ability
{
    protected SylvieAbility(Sylvie owner, int id, string name, AbilityCategory category = AbilityCategory.None)
        : base(owner, id, name, category) { }

    protected Sylvie Sylvie => (Sylvie)Owner;

    public double ManaCost { get; protected set; }

    public virtual double ManaCostNow(SimTime now) => Sylvie.ManaCostOf(this, ManaCost, now);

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

    protected void PayMana(SimulationContext ctx)
    {
        double cost = ManaCostNow(ctx.CurrentTime);
        if (cost > 0) Sylvie.SpendMana(cost, ctx);
    }

    protected HealingDone FlutterflyHeal(SimulationContext ctx, PartyMember member, double coefficient, bool periodic, int logId)
    {
        var done = Heal(ctx, member, coefficient * Sylvie.FlutterflyHealing(member, ctx.CurrentTime), periodic, logId);
        if (done.Raw > 0) Sylvie.RaiseFlutterflyHealed(ctx, member, done);
        return done;
    }
}
