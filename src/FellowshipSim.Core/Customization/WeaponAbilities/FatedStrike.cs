namespace FellowshipSim.Core.Customization.WeaponAbilities;

public partial class FatedStrike : Ability
{
    public const double Coefficient = 7.39;
    public const double CleaveCoefficient = 2.874;
    public const int GloriousPurposeEffectId = 80;

    public static readonly AuraDef GloriousPurpose = AuraDef.Tuned(t => AuraDef.Effect("Glorious Purpose", GloriousPurposeEffectId,
        t.Of<Tuning>().BuffDuration,
        modifiers: StatModifier.Increased(StatType.CooldownRecovery, t.Of<Tuning>().BuffCooldownRecoveryMultiplier)));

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
        var falloff = nearby.Count > Tuned.CleaveDamageFalloffTargetCountThreshold ? Math.Sqrt((double)Tuned.CleaveDamageFalloffTargetCountThreshold / nearby.Count) : 1.0;
        for (var i = 0; i < nearby.Count; i++) DealDamage(ctx, nearby[i], damageMultiplier: Tuned.CleaveCoefficient / Coefficient * falloff);
        Owner.Auras.Apply(GloriousPurpose, ctx.CurrentTime);
    }
}
