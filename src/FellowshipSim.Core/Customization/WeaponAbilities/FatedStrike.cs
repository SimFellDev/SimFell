namespace FellowshipSim.Core.Customization.WeaponAbilities;

public partial class FatedStrike : Ability
{
    public const double Coefficient = 7.39;
    public const double CleaveCoefficient = 2.874;
    public const int GloriousPurposeEffectId = 80;

    public static readonly AuraDef GloriousPurpose = AuraDef.Effect("Glorious Purpose", GloriousPurposeEffectId, Constants.BuffDuration,
        modifiers: StatModifier.Increased(StatType.CooldownRecovery, Constants.BuffCooldownRecoveryMultiplier));

    public FatedStrike(Hero owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        TargetedOffensive = true;
        BaseCoefficient = Coefficient;
        SetCooldown(AbilityCooldown);
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        TriggerCooldown(ctx);
        DealDamage(ctx, target);
        var nearby = ctx.Outcomes.SelectTargets(DamageLogId, ctx.ActiveEnemiesExcept(target), ctx);
        double falloff = nearby.Count > Constants.CleaveDamageFalloffTargetCountThreshold ? Math.Sqrt((double)Constants.CleaveDamageFalloffTargetCountThreshold / nearby.Count) : 1.0;
        for (int i = 0; i < nearby.Count; i++) DealDamage(ctx, nearby[i], damageMultiplier: CleaveCoefficient / Coefficient * falloff);
        Owner.Auras.Apply(GloriousPurpose, ctx.CurrentTime);
    }
}
