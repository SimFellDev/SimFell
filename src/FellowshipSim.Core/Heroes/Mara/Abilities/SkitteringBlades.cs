namespace FellowshipSim.Core.Heroes.Mara.Abilities;

public partial class SkitteringBlades : MaraAbility
{
    public SkitteringBlades(Mara owner) : this(owner, AbilityId, AbilityName)
    {
        UnusableInStealth = true;
    }

    protected SkitteringBlades(Mara owner, int id, string name) : base(owner, id, name, AbilityCategory)
    {
        var tuned = Tunings.Of<Tuning>();
        BaseCoefficient = tuned.AgilityCoefficient;
        EnergyCost = tuned.AbilityCost;
        AoeTargetThreshold = tuned.NumTargetsDamageFalloffThreshold;
        BreaksStealth = true;
        Hit += (in hit) =>
        {
            if (hit.SimContext is { } ctx) GenerateComboPoints(ctx, hit.IsCrit ? Tuned.ComboPointGainAtCrit : Tuned.ComboPointGainPerHit, hit.Target);
        };
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        Pay(ctx);
        DealAoeDamage(ctx, EnemiesAround(ctx, target));
    }

    protected static IReadOnlyList<EnemyTarget> EnemiesAround(SimulationContext ctx, EnemyTarget? target) =>
        ctx.ActiveEnemies.Count == 0 && target is { IsSleeping: false } ? [target] : ctx.ActiveEnemies;
}
