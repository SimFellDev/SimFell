namespace FellowshipSim.Core.Heroes.Xavian.Abilities;

public partial class DecreeOfTheSun : XavianAbility
{
    public const double TargetThreshold = 8;

    public static readonly AuraDef Immunity = AuraDef.Effect(AbilityName, 2557, Constants.SelfBuffImmunityDuration,
        modifiers: StatModifier.More(StatType.DamageMitigationScale, 0.0));

    public const double DamageReductionMultiplier = 0.5;

    public static readonly AuraDef DamageReduction = AuraDef.Effect("Decree of the Sun: Reduction", 2558, Constants.SelfBuffDamageReductionDuration,
        modifiers: StatModifier.More(StatType.IncomingDamageMultiplier, DamageReductionMultiplier));

    public const double HealPeriodSeconds = 1.0;

    public DecreeOfTheSun(Xavian owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        BaseCoefficient = Constants.AoeDamageDamageStrengthCoefficient;
        AoeTargetThreshold = TargetThreshold;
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
        var pulses = (int)Math.Round((Constants.SelfBuffImmunityDuration + Constants.SelfBuffDamageReductionDuration) / HealPeriodSeconds);
        for (var pulse = 1; pulse <= pulses; pulse++)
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
