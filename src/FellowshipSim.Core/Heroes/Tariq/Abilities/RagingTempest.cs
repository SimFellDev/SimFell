namespace FellowshipSim.Core.Heroes.Tariq.Abilities;

public partial class RagingTempest : TariqAbility
{
    public const double Coefficient = 10.06;
    public const int BuffEffectId = 1766;
    public const double BuffSeconds = 20.0;
    public const int MaxStacks = 20;
    public const double LandingSeconds = 0.30;

    public static readonly AuraDef Buff = AuraDef.Tuned(t => AuraDef.Effect("Raging Tempest", BuffEffectId,
        t.Of<Tuning>().BuffSeconds, t.Of<Tuning>().MaxStacks,
        StatModifier.Add(StatType.Expertise, t.Of<Tuning>().PulsatingSingleDamageSelfBuffCritChanceIncreasePerStack)) with { ReapplyKeepsExpiry = true });

    private readonly RagingCurrents _currents;

    public RagingTempest(Tariq owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        BaseCoefficient = Coefficient;
        AoeTargetThreshold = Tunings.Of<Tuning>().AoeImpactTargetThresholdForDamageScale;
        IgnoresGcd = true;
        _currents = new RagingCurrents(owner);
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
        var hero = Tariq;
        hero.Resources.Consume(Hero.SpiritPoints, Math.Min(hero.SpiritAbilityCost, hero.ResourceAmount(Hero.SpiritPoints)));
        hero.ActivateSpiritOfHeroism(ctx);
        hero.Auras.Remove(ThunderCall.Buff, ctx.CurrentTime);
        hero.Auras.Apply(Buff, ctx.CurrentTime);
        ctx.Schedule(SimTime.FromSeconds(Tuned.LandingSeconds),
            c => DealAoeDamage(c, WildSwing.AreaAround(c, target), extraCritChance: hero.LightningCritChance), Name);

        PeriodicEffect.BeginHasted(ctx, hero, RagingCurrents.AbilityName, Tuned.BuffSeconds, _currents.Tuned.PeriodSeconds,
            tickOnStart: false, partialFinalTick: false, onTick: (c, _) => _currents.Strike(c), damageLogId: _currents.DamageLogId);
    }
}
