namespace FellowshipSim.Core.Customization.WeaponAbilities;

public partial class SahrilsWrath : Ability
{
    public const int SunderingWrathEffectId = 75;

    public static readonly AuraDef SunderingWrath = AuraDef.Effect("Sundering Wrath", SunderingWrathEffectId, Constants.BuffDuration,
        Constants.BuffMaxStacks, StatModifier.Add(StatType.CritChance, Constants.BuffCriticalStrikeBonusPerStack));

    public SahrilsWrath(Hero owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        BaseCoefficient = Constants.DamagePrimaryAttributeCoefficient;
        SetCooldown(AbilityCooldown);
        AoeTargetThreshold = Constants.DamageDamageFalloffTargetCountThreshold;
        IgnoresGcd = true;
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        TriggerCooldown(ctx);
        IReadOnlyList<EnemyTarget> enemies = ctx.ActiveEnemies.Count == 0 && target is { IsSleeping: false } ? [target] : ctx.ActiveEnemies;
        var struck = ctx.Outcomes.SelectTargets(DamageLogId, enemies, ctx);
        if (struck.Count == 0) return;
        double falloff = struck.Count > Constants.DamageDamageFalloffTargetCountThreshold ? Math.Sqrt((double)Constants.DamageDamageFalloffTargetCountThreshold / struck.Count) : 1.0;
        for (int i = 0; i < struck.Count; i++) DealDamage(ctx, struck[i], damageMultiplier: falloff);
        Owner.Auras.Apply(SunderingWrath, ctx.CurrentTime, stacks: Math.Min(struck.Count, Constants.BuffMaxStacks));
    }
}
