namespace FellowshipSim.Core.Heroes.Xavian.Abilities;

/// <summary>
/// Ability 1853 (Spirit ability): "Envelope yourself in solar power, making you Immune to all damage for 3 seconds, ending
/// with an explosion of light that deals magical damage to nearby enemies. Once the immunity fades, you take 50% reduced
/// damage for another 5 seconds. ... Can be used during Global Cooldown." Grants Spirit of Heroism.
/// </summary>
public partial class DecreeOfTheSun : XavianAbility
{
    /// <summary>Game data targetCountFalloff: effect 2561, threshold 8; maxTargets 20.</summary>
    public const double TargetThreshold = 8;

    /// <summary>
    /// Effect 2557: immune to all damage for 3 seconds, DamageMitigationScale Override 0 (the engine's MultiplyCompound 0 of
    /// the base 1); the explosion is at its end. The outcome roll comes first (driver 0x1450DD10A to 0x1450DD1D3), so Xavian
    /// still parries, and the absorbs take their part of the whole hit before the scale (0x1450DD3DE to 0x1450DD3F6).
    /// </summary>
    public static readonly AuraDef Immunity = AuraDef.Effect(AbilityName, 2557, Constants.SelfBuffImmunityDuration,
        modifiers: StatModifier.More(StatType.DamageMitigationScale, 0.0));

    /// <summary>Damage taken × this in the 5 seconds after the immunity (effect 2558, IncomingDamageMultiplier, MultiplyCompound).</summary>
    public const double DamageReductionMultiplier = 0.5;

    /// <summary>Effect 2558: the 5 seconds after the immunity, applied by its normal end (<c>OnCompleteNormal</c>).</summary>
    public static readonly AuraDef DamageReduction = AuraDef.Effect("Decree of the Sun: Reduction", 2558, Constants.SelfBuffDamageReductionDuration,
        modifiers: StatModifier.More(StatType.IncomingDamageMultiplier, DamageReductionMultiplier));

    /// <summary>
    /// The heal's period: <c>AoeHeal.PulsePeriod</c> 1.0 s (granted ability 1851, <c>..._PeriodicHeal</c>, TickAsync at offset 360,
    /// no tick at its start), for the immunity and the reduction: SelfBuff 2559's duration is set to 3 + 5 s
    /// (<c>GA_Sune_SelfImmunityAndAoeHeal</c> ubergraph 438 to 691).
    /// </summary>
    public const double HealPeriodSeconds = 1.0;

    public DecreeOfTheSun(Xavian owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        BaseCoefficient = Constants.AoeDamageDamageStrengthCoefficient;
        AoeTargetThreshold = TargetThreshold;
        IgnoresGcd = true;
    }

    /// <summary>Xavian's Spirit ability: it needs and spends the Spirit ability's cost in Spirit Points.</summary>
    protected override bool CanCast(SimulationContext ctx, bool explain, out string? reason)
    {
        double points = Owner.ResourceAmount(Hero.SpiritPoints);
        if (points < Owner.SpiritAbilityCost)
        {
            reason = explain ? $"{Name} needs {Owner.SpiritAbilityCost:0} Spirit Points (have {points:0.#})" : null;
            return false;
        }
        return base.CanCast(ctx, explain, out reason);
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        var hero = Xavian;
        hero.Resources.Consume(Hero.SpiritPoints, Math.Min(hero.SpiritAbilityCost, hero.ResourceAmount(Hero.SpiritPoints)));
        hero.ActivateSpiritOfHeroism(ctx);
        var immunity = hero.Auras.Apply(Immunity, ctx.CurrentTime);
        // The heal: Strength × AoeHealHealStrengthCoefficient a pulse on every living party member (AcquireTargets_AllParty
        // AndRaidMembers, within 3000; a sim has no positions), preset HeroPhysicalArea (crit, Expertise, healing taken).
        int pulses = (int)Math.Round((Constants.SelfBuffImmunityDuration + Constants.SelfBuffDamageReductionDuration) / HealPeriodSeconds);
        for (int pulse = 1; pulse <= pulses; pulse++)
        {
            ctx.Schedule(SimTime.FromSeconds(pulse * HealPeriodSeconds), c =>
            {
                foreach (var member in c.Party)
                    if (!member.Health.IsDead) Heal(c, member, Constants.AoeHealHealStrengthCoefficient, periodic: true);
            }, AbilityName);
        }
        ctx.ScheduleAt(immunity.ExpiresAt, c =>
        {
            hero.Auras.Apply(DamageReduction, c.CurrentTime);
            if (c.ActiveEnemies.Count > 0) DealAoeDamage(c, c.ActiveEnemies);
        }, AbilityName);
    }
}
