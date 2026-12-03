namespace FellowshipSim.Core.Heroes.Aeona.Abilities;

public abstract class AeonaAbility : Ability
{
    protected AeonaAbility(Aeona owner, int id, string name, AbilityCategory category = AbilityCategory.None)
        : base(owner, id, name, category)
    {
        Hit += (in DamageContext hit) => _landingCrit = hit.IsCrit;
    }

    private bool _landingCrit;

    public event Action<SimulationContext, EnemyTarget, double, bool>? Dealt;

    protected void DealReported(SimulationContext ctx, EnemyTarget target, double damageMultiplier = 1.0, double extraCritChance = 0.0) =>
        DealDamage(ctx, target, damageMultiplier, extraCritChance: extraCritChance,
            onLanded: (c, dealt) => { if (dealt > 0) Dealt?.Invoke(c, target, dealt, _landingCrit); });

    protected void DealReported(SimulationContext ctx, EnemyTarget target, SimulationContext.HitNumbers numbers)
    {
        var hit = ctx.RentHit(Owner, target, DamageLogId, Name, canCrit: true, forcedCrit: null,
            onLanded: (c, dealt) => { if (dealt > 0) Dealt?.Invoke(c, target, dealt, _landingCrit); }, snapshot: true);
        hit.FromAbility(this, 1.0, 0.0, 0.0);
        hit.KeepNumbers(numbers);
        ctx.ApplyDamage(hit);
    }

    protected Aeona Aeona => (Aeona)Owner;

    public double ManaCost { get; protected set; }

    public double ChronaCost { get; protected set; }

    public List<Func<SimTime, double>> ManaCostMultipliers { get; } = new();

    public double ManaCostAt(SimTime now)
    {
        double cost = ManaCost;
        foreach (var multiplier in ManaCostMultipliers) cost *= multiplier(now);
        return cost;
    }

    public bool IsChronaSpender => ChronaCost > 0;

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

    protected void GainChrona(SimulationContext ctx, bool crit, double amount, double critAmount, EnemyTarget? from = null) =>
        Aeona.GainChrona(ctx, crit ? critAmount : amount, from);

    protected static double Falloff(int count, double threshold) =>
        threshold > 0 && count > threshold ? Math.Sqrt(threshold / count) : 1.0;
}
