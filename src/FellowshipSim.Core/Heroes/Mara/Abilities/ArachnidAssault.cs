namespace FellowshipSim.Core.Heroes.Mara.Abilities;

public partial class ArachnidAssault : Finisher
{
    private static readonly TallyName CloneTallyName = TallyName.Of(MatriarchMacabre.CloneHitName(AbilityName));

    public ArachnidAssault(Mara owner) : base(owner, AbilityId, AbilityName)
    {
        var tuned = Tunings.Of<Tuning>();
        BaseCoefficient = tuned.AgilityCoefficient;
        EnergyCost = tuned.AbilityCost;
        AoeTargetThreshold = tuned.NumTargetsDamageFalloffThreshold;
    }

    protected override void Strike(SimulationContext ctx, EnemyTarget target, int points)
    {
        var multiplier = ComboPointMultiplier(Tuned.DamageMultiplierPerComboPoint, points);
        var struck = ctx.Outcomes.SelectTargets(DamageLogId, EnemiesAround(ctx, target), ctx).ToArray();
        var falloff = struck.Length > Tuned.NumTargetsDamageFalloffThreshold
            ? Math.Sqrt((double)Tuned.NumTargetsDamageFalloffThreshold / struck.Length)
            : 1.0;
        var clones = Mara.Matriarch.KeepCast(this, ctx, multiplier * falloff * CastDamageMultiplier, CurrentCast?.CritChance ?? 0.0);
        foreach (var enemy in struck) DealDamage(ctx, enemy, damageMultiplier: multiplier * falloff);
        Mara.Matriarch.Imitate(ctx, struck.Length, (c, _) =>
        {
            for (var i = 0; i < struck.Length; i++)
            {
                var enemy = struck[i];
                c.Schedule(SimTime.FromSeconds(i * PeriodicEffect.ServerFrameSeconds), cc =>
                {
                    if (enemy.IsSleeping) return;
                    var next = cc.Outcomes.ChooseTarget(DamageLogId, struck, cc, preferred: enemy) ?? enemy;
                    DealKeptHit(cc, next, Mara.Matriarch.StrikeNumbers(cc, clones, next), CloneTallyName);
                }, Name);
            }
        });
    }

    private static IReadOnlyList<EnemyTarget> EnemiesAround(SimulationContext ctx, EnemyTarget? target) =>
        ctx.ActiveEnemies.Count == 0 && target is { IsSleeping: false } ? [target] : ctx.ActiveEnemies;
}
