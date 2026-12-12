namespace FellowshipSim.Core.Heroes.Xavian.Abilities;

public abstract class XavianAbility : Ability
{
    protected XavianAbility(Xavian owner, int id, string name, AbilityCategory category = AbilityCategory.None)
        : base(owner, id, name, category) { }

    protected Xavian Xavian => (Xavian)Owner;

    public double ManaCost { get; protected set; }

    protected override bool CanCast(SimulationContext ctx, bool explain, out CastRefusal refusal)
    {
        var mana = Xavian.ManaHeld;
        if (mana < ManaCost)
        {
            refusal = new(CastRefusalKind.Requirement, explain ? $"{Name} needs {ManaCost:0.#} Mana (have {mana:0.#})" : null);
            return false;
        }
        return base.CanCast(ctx, explain, out refusal);
    }

    protected void PayMana(SimulationContext ctx)
    {
        if (ManaCost > 0) Xavian.SpendMana(ManaCost, ctx);
    }

    protected void DealToEach(SimulationContext ctx, IReadOnlyList<EnemyTarget> struck, double threshold, double damageMultiplier = 1.0,
        int? overrideId = null, double extraCritChance = 0.0)
    {
        var falloff = Falloff(struck.Count, threshold);
        for (var i = 0; i < struck.Count; i++)
        {
            DealDamage(ctx, struck[i], damageMultiplier * falloff, overrideId: overrideId, extraCritChance: extraCritChance);
        }
    }

    internal static IReadOnlyList<EnemyTarget> Area(SimulationContext ctx, EnemyTarget? target) =>
        ctx.ActiveEnemies.Count > 0 ? ctx.ActiveEnemies : target is { IsSleeping: false } ? [target] : [];

    protected static double Falloff(int count, double threshold) =>
        threshold > 0 && count > threshold ? Math.Sqrt(threshold / count) : 1.0;
}
