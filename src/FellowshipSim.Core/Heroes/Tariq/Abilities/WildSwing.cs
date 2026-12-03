namespace FellowshipSim.Core.Heroes.Tariq.Abilities;

public partial class WildSwing : TariqAbility
{
    public const double FuryGain = 3.0;
    public const double AvoidChance = 0.07;
    public const string AvoidedProcKey = "wild_swing_avoided";

    public WildSwing(Tariq owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        TargetedOffensive = true;
        BaseCoefficient = Constants.StrengthCoefficient;
        SetCooldown(AbilityGlobalCooldown, scalesWithHaste: true);
        IgnoresCooldownRecovery = true;
        AoeTargetThreshold = Constants.TargetThresholdForDamageScale;
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        TriggerCooldown(ctx);
        Tariq.GainFury(FuryGain, ctx, target);
        double recklessness = 1.0 + Owner.CritChance(ctx.CurrentTime);
        var struck = ctx.Outcomes.SelectTargets(DamageLogId, AreaAround(ctx, target), ctx);
        double falloff = struck.Count > Constants.TargetThresholdForDamageScale ? Math.Sqrt((double)Constants.TargetThresholdForDamageScale / struck.Count) : 1.0;
        for (int i = 0; i < struck.Count; i++)
        {
            bool avoided = ctx.Outcomes.RollProc(AvoidedProcKey, AvoidChance, ctx, struck[i]);
            DealDamage(ctx, struck[i], avoided ? 0.0 : recklessness * falloff, canCrit: false);
        }
    }

    internal static IReadOnlyList<EnemyTarget> AreaAround(SimulationContext ctx, EnemyTarget? target) =>
        ctx.ActiveEnemies.Count == 0 && target is { IsSleeping: false } ? [target] : ctx.ActiveEnemies;
}
