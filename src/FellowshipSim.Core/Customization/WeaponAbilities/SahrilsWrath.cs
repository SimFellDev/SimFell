namespace FellowshipSim.Core.Customization.WeaponAbilities;

public partial class SahrilsWrath : Ability
{
    public const int SunderingWrathEffectId = 75;

    public static readonly AuraDef SunderingWrath = AuraDef.Tuned(t => AuraDef.Effect("Sundering Wrath", SunderingWrathEffectId,
        t.Of<Tuning>().BuffDuration, t.Of<Tuning>().BuffMaxStacks,
        StatModifier.Add(StatType.CritChance, t.Of<Tuning>().BuffCriticalStrikeBonusPerStack)));

    public SahrilsWrath(Hero owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        var tuned = Tunings.Of<Tuning>();
        BaseCoefficient = tuned.DamagePrimaryAttributeCoefficient;
        SetCooldown(AbilityCooldown);
        AoeTargetThreshold = tuned.DamageDamageFalloffTargetCountThreshold;
        IgnoresGcd = true;
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        TriggerCooldown(ctx);
        var enemies = ctx.ActiveEnemies.Count == 0 && target is { IsSleeping: false } ? [target] : ctx.ActiveEnemies;
        var struck = ctx.Outcomes.SelectTargets(DamageLogId, enemies, ctx);
        if (struck.Count == 0) return;
        var falloff = struck.Count > Tuned.DamageDamageFalloffTargetCountThreshold ? Math.Sqrt((double)Tuned.DamageDamageFalloffTargetCountThreshold / struck.Count) : 1.0;
        for (var i = 0; i < struck.Count; i++) DealDamage(ctx, struck[i], damageMultiplier: falloff);
        var stacks = Math.Min(struck.Count, Tuned.BuffMaxStacks);
        if (stacks > 0) Owner.Auras.Apply(SunderingWrath, ctx.CurrentTime, stacks: stacks);
    }
}
