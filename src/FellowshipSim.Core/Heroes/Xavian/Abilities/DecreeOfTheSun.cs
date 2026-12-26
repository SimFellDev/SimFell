namespace FellowshipSim.Core.Heroes.Xavian.Abilities;

public partial class DecreeOfTheSun : XavianAbility
{
    public const double TargetThreshold = 8;

    public const double ImmunityDamageMultiplier = 0.0;

    public const int ImmunityEffectId = 2557;

    public static readonly AuraDef Immunity = AuraDef.Tuned(t => AuraDef.Effect(AbilityName, ImmunityEffectId, t.Of<Tuning>().SelfBuffImmunityDuration,
        modifiers: StatModifier.More(StatType.DamageMitigationScale, t.Of<Tuning>().ImmunityDamageMultiplier)));

    public const double DamageReductionMultiplier = 0.5;

    public const int DamageReductionEffectId = 2558;

    public static readonly AuraDef DamageReduction = AuraDef.Tuned(t => AuraDef.Effect("Decree of the Sun: Reduction", DamageReductionEffectId,
        t.Of<Tuning>().SelfBuffDamageReductionDuration,
        modifiers: StatModifier.More(StatType.IncomingDamageMultiplier, t.Of<Tuning>().DamageReductionMultiplier)));

    public const double HealPeriodSeconds = 1.0;

    public DecreeOfTheSun(Xavian owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        var tuned = Tunings.Of<Tuning>();
        BaseCoefficient = tuned.AoeDamageDamageStrengthCoefficient;
        AoeTargetThreshold = tuned.TargetThreshold;
        IgnoresGcd = true;
    }

    protected override bool CanCast(SimulationContext ctx, bool explain, out CastRefusal refusal)
    {
        var points = Owner.ResourceAmount(Hero.SpiritPoints);
        if (points < Owner.SpiritAbilityCost)
        {
            refusal = new(CastRefusalKind.Requirement, explain ? $"{Name} needs {Owner.SpiritAbilityCost:0} Spirit Points (have {points:0.#})" : null);
            return false;
        }
        return base.CanCast(ctx, explain, out refusal);
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        var hero = Xavian;
        hero.Resources.Consume(Hero.SpiritPoints, Math.Min(hero.SpiritAbilityCost, hero.ResourceAmount(Hero.SpiritPoints)));
        hero.ActivateSpiritOfHeroism(ctx);
        var immunity = hero.Auras.Apply(Immunity, ctx.CurrentTime);
        PeriodicEffect.Begin(ctx, Name, Tuned.SelfBuffImmunityDuration + Tuned.SelfBuffDamageReductionDuration, Tuned.HealPeriodSeconds,
            tickOnStart: false, partialFinalTick: false,
            onTick: (c, _) =>
            {
                foreach (var member in c.Party)
                    if (!member.Health.IsDead) Heal(c, member, Tuned.AoeHealHealStrengthCoefficient, periodic: true);
            });
        ctx.ScheduleAt(immunity.ExpiresAt, c =>
        {
            hero.Auras.Apply(DamageReduction, c.CurrentTime);
            if (c.ActiveEnemies.Count > 0) DealAoeDamage(c, c.ActiveEnemies);
        }, AbilityName);
    }
}
