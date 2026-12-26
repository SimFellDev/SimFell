namespace FellowshipSim.Core.Heroes.Tariq.Abilities;

public partial class WildSwing : TariqAbility
{
    public const double FuryGain = 3.0;

    public WildSwing(Tariq owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        TargetedOffensive = true;
        var tuned = Tunings.Of<Tuning>();
        BaseCoefficient = tuned.StrengthCoefficient;
        SetCooldown(tuned.AbilityGlobalCooldown, scalesWithHaste: true);
        IgnoresCooldownRecovery = true;
        IgnoresCooldownReduction = true;
        AoeTargetThreshold = tuned.TargetThresholdForDamageScale;
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        TriggerCooldown(ctx);
        Tariq.GainFury(Tuned.FuryGain, ctx, target);
        var recklessness = 1.0 + Owner.CritChance(ctx.CurrentTime);
        var struck = ctx.Outcomes.SelectTargets(DamageLogId, AreaAround(ctx, target), ctx);
        var falloff = struck.Count > Tuned.TargetThresholdForDamageScale ? Math.Sqrt((double)Tuned.TargetThresholdForDamageScale / struck.Count) : 1.0;
        for (var i = 0; i < struck.Count; i++)
        {
            DealDamage(ctx, struck[i], recklessness * falloff, canCrit: false);
        }
    }

    internal static IReadOnlyList<EnemyTarget> AreaAround(SimulationContext ctx, EnemyTarget? target) =>
        ctx.ActiveEnemies.Count == 0 && target is { IsSleeping: false } ? [target] : ctx.ActiveEnemies;
}
