namespace FellowshipSim.Core.Heroes.Aeona.Abilities;

// Each ability lists its game values as constants at the top (IDs and numbers from the game data).

/// <summary>
/// Base for Aeona's abilities: a Mana cost or a Chrona cost, both waived during Epoch Break, and the Chrona a hit gains.
/// </summary>
public abstract class AeonaAbility : Ability
{
    protected AeonaAbility(Aeona owner, int id, string name, AbilityCategory category = AbilityCategory.None)
        : base(owner, id, name, category)
    {
        Hit += (in DamageContext hit) => _landingCrit = hit.IsCrit;
    }

    // The crit of the hit landing now: a hit's Hit comes just before its onLanded.
    private bool _landingCrit;

    /// <summary>
    /// A hit of the ability landed with damage (Relay, Chrona, talents): its target, its damage and whether it crit.
    /// </summary>
    public event Action<SimulationContext, EnemyTarget, double, bool>? Dealt;

    /// <summary>One hit on <paramref name="target"/>; as it lands with damage, <see cref="Dealt"/> is raised.</summary>
    protected void DealReported(SimulationContext ctx, EnemyTarget target, double damageMultiplier = 1.0, double extraCritChance = 0.0) =>
        DealDamage(ctx, target, damageMultiplier, extraCritChance: extraCritChance,
            onLanded: (c, dealt) => { if (dealt > 0) Dealt?.Invoke(c, target, dealt, _landingCrit); });

    /// <summary>
    /// One hit on <paramref name="target"/> with <paramref name="numbers"/> read earlier (a snapshot): its crit and spread are
    /// rolled now. As it lands with damage, <see cref="Dealt"/> is raised.
    /// </summary>
    protected void DealReported(SimulationContext ctx, EnemyTarget target, SimulationContext.HitNumbers numbers)
    {
        var hit = ctx.RentHit(Owner, target, DamageLogId, Name, canCrit: true, forcedCrit: null,
            onLanded: (c, dealt) => { if (dealt > 0) Dealt?.Invoke(c, target, dealt, _landingCrit); }, snapshot: true);
        hit.FromAbility(this, 1.0, 0.0, 0.0);
        hit.KeepNumbers(numbers);
        ctx.ApplyDamage(hit);
    }

    protected Aeona Aeona => (Aeona)Owner;

    /// <summary>The ability's Mana cost (0 for none).</summary>
    public double ManaCost { get; protected set; }

    /// <summary>The ability's Chrona cost (0 for none): a Chrona spender's.</summary>
    public double ChronaCost { get; protected set; }

    /// <summary>Multipliers on the Mana cost (Chrono Trigger on Unfolding Doom).</summary>
    public List<Func<SimTime, double>> ManaCostMultipliers { get; } = new();

    /// <summary>The Mana cost now, with its multipliers.</summary>
    public double ManaCostAt(SimTime now)
    {
        double cost = ManaCost;
        foreach (var multiplier in ManaCostMultipliers) cost *= multiplier(now);
        return cost;
    }

    public bool IsChronaSpender => ChronaCost > 0;

    /// <summary>
    /// Needs <see cref="ManaCostAt"/> Mana and <see cref="ChronaCost"/> Chrona (none during Epoch Break, and no Chrona for a
    /// spender a free-spender effect covers), then the cooldown.
    /// </summary>
    protected override bool CanCast(SimulationContext ctx, bool explain, out string? reason)
    {
        var now = ctx.CurrentTime;
        if (!Aeona.CastsAreFree(now))
        {
            double mana = Aeona.ManaHeld, manaCost = ManaCostAt(now);
            if (mana < manaCost)
            {
                reason = explain ? $"{Name} needs {manaCost:0.#} Mana (have {mana:0.#})" : null;
                return false;
            }
            double chrona = Aeona.ChronaHeld;
            if (IsChronaSpender && chrona < ChronaCost && !Aeona.ChronaSpenderIsFree(ctx, spend: false))
            {
                reason = explain ? $"{Name} needs {ChronaCost:0.#} Chrona (have {chrona:0.#})" : null;
                return false;
            }
        }
        return base.CanCast(ctx, explain, out reason);
    }

    /// <summary>
    /// Pays the cast's costs: nothing during Epoch Break; a spender's Chrona unless a free-spender effect covers it, and then
    /// that effect's charge; the Mana (a Spirit Refund may give it back). A spender raises <see cref="Aeona.ChronaSpent"/>.
    /// </summary>
    protected void PayCosts(SimulationContext ctx)
    {
        var now = ctx.CurrentTime;
        bool free = Aeona.CastsAreFree(now);
        if (IsChronaSpender)
        {
            if (!free && !Aeona.ChronaSpenderIsFree(ctx, spend: true)) Aeona.SpendResource(Aeona.Chrona, ChronaCost, ctx);
            Aeona.RaiseChronaSpent(ctx, this);
        }
        double manaCost = ManaCostAt(now);
        if (!free && manaCost > 0) Aeona.SpendResource(Aeona.Mana, manaCost, ctx);
    }

    /// <summary>Gains <paramref name="amount"/> Chrona, or <paramref name="critAmount"/> for a crit.</summary>
    protected void GainChrona(SimulationContext ctx, bool crit, double amount, double critAmount, EnemyTarget? from = null) =>
        Aeona.GainChrona(ctx, crit ? critAmount : amount, from);

    /// <summary>The share of a hit's damage on each of <paramref name="count"/> enemies: sqrt(T/N) beyond <paramref name="threshold"/>.</summary>
    protected static double Falloff(int count, double threshold) =>
        threshold > 0 && count > threshold ? Math.Sqrt(threshold / count) : 1.0;
}
