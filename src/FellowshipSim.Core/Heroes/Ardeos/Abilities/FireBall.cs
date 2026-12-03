namespace FellowshipSim.Core.Heroes.Ardeos.Abilities;

public partial class FireBall : ArdeosAbility
{
    public const double DotFractionOfHit = 0.20;
    public const double ImpactDelaySeconds = 0.97;

    public FireBallDot Dot { get; }

    public double DotFraction { get; set; } = DotFractionOfHit;

    public FireBall(Ardeos owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        BaseCoefficient = Constants.AoeDamageIntellectCoefficient;
        SetCooldown(AbilityCooldown, AbilityCharges, scalesWithHaste: true);
        AoeTargetThreshold = Constants.DamageScalingTargetCountThreshold;
        Dot = new FireBallDot(owner);
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        TriggerCooldown(ctx);
        double castCrit = CurrentCast?.CritChance ?? 0.0;
        double castDamage = CastDamageMultiplier;
        ctx.Schedule(SimTime.FromSeconds(ImpactDelaySeconds), c => Strike(c, target, castCrit, castDamage), Name);
    }

    private void Strike(SimulationContext ctx, EnemyTarget target, double castCrit, double castDamage)
    {
        IReadOnlyList<EnemyTarget> enemies = ctx.ActiveEnemies.Count == 0 && target is { IsSleeping: false } ? [target] : ctx.ActiveEnemies;
        var struck = ctx.Outcomes.SelectTargets(DamageLogId, enemies, ctx);
        if (struck.Count == 0) return;
        double falloff = struck.Count > Constants.DamageScalingTargetCountThreshold ? Math.Sqrt((double)Constants.DamageScalingTargetCountThreshold / struck.Count) : 1.0;
        foreach (var enemy in struck)
        {
            DealDamage(ctx, enemy, damageMultiplier: falloff * castDamage, extraCritChance: castCrit, onLanded: (c, dealt) =>
            {
                if (dealt > 0) Ardeos.Dots.Apply(c, Dot, enemy, pool: dealt * DotFraction, cinderScale: falloff);
            });
        }
    }
}
