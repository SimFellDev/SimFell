namespace FellowshipSim.Core.Heroes.Tariq.Abilities;

public abstract class TariqAbility : Ability
{
    protected TariqAbility(Tariq owner, int id, string name, AbilityCategory category = AbilityCategory.None)
        : base(owner, id, name, category) { }

    protected Tariq Tariq => (Tariq)Owner;

    protected bool CanPay(SimulationContext ctx, double cost, bool explain, out CastRefusal refusal)
    {
        var fury = Owner.ResourceAmount(Tariq.Fury);
        if (fury < cost)
        {
            refusal = new(CastRefusalKind.Requirement, explain ? $"{Name} needs {cost:0.#} Fury (have {fury:0.#})" : null);
            return false;
        }
        return base.CanCast(ctx, explain, out refusal);
    }

    protected void DealToEach(SimulationContext ctx, IReadOnlyList<EnemyTarget> struck, double threshold, double damageMultiplier = 1.0,
        TallyName? overrideName = null, int? overrideId = null, double extraCritChance = 0.0)
    {
        var falloff = threshold > 0 && struck.Count > threshold ? Math.Sqrt(threshold / struck.Count) : 1.0;
        for (var i = 0; i < struck.Count; i++)
        {
            DealDamage(ctx, struck[i], damageMultiplier * falloff, overrideName: overrideName, overrideId: overrideId, extraCritChance: extraCritChance);
        }
    }
}
