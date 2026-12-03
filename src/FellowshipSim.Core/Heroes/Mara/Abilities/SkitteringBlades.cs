namespace FellowshipSim.Core.Heroes.Mara.Abilities;

public partial class SkitteringBlades : MaraAbility
{
    public SkitteringBlades(Mara owner) : this(owner, AbilityId, AbilityName)
    {
        UnusableInStealth = true;
    }

    protected SkitteringBlades(Mara owner, int id, string name) : base(owner, id, name, AbilityCategory)
    {
        BaseCoefficient = Constants.AgilityCoefficient;
        EnergyCost = AbilityCost;
        AoeTargetThreshold = Constants.NumTargetsDamageFalloffThreshold;
        BreaksStealth = true;
        Hit += (in hit) =>
        {
            if (hit.SimContext is { } ctx) GenerateComboPoints(ctx, hit.IsCrit ? Constants.ComboPointGainAtCrit : Constants.ComboPointGainPerHit, hit.Target);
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
