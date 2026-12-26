namespace FellowshipSim.Core.Heroes.Gunde.Abilities;

public partial class BloodboundSpirit : GundeAbility
{
    public const int Pulses = 5;
    public const double FirstPulseSeconds = 0.035;
    public const int BuffEffectId = 3242;
    public const double BuffDamage = 1.25;

    public static readonly AuraDef Buff = AuraDef.Tuned(t => AuraDef.Effect(AbilityName, BuffEffectId, t.Of<Tuning>().SelfBuffDuration));

    public BloodboundSpirit(Gunde owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        var tuned = Tunings.Of<Tuning>();
        BaseCoefficient = tuned.StrengthCoefficient;
        AoeTargetThreshold = tuned.DamageScalingTargetCountThreshold;
        RendShare = tuned.PerTargetAccumulatedBleedDamageToDotScaler;
        RendShareScaler = tuned.DotScaler;
        owner.AbilityDamageMultipliers.Add((ability, now) =>
            ability is HeartSplitter or GrimCarve && owner.Auras.HasAura(Buff, now) ? Tuned.BuffDamage : 1.0);
    }

    public override bool TakesRendEmpowerments => false;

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
        var hero = Gunde;
        hero.Resources.Consume(Hero.SpiritPoints, Math.Min(hero.SpiritAbilityCost, hero.ResourceAmount(Hero.SpiritPoints)));
        hero.ActivateSpiritOfHeroism(ctx);
        hero.Auras.Apply(Buff, ctx.CurrentTime);
        var rend = BeginRend(ctx);
        SimulationContext.HitNumbers? first = null;
        for (var i = 0; i < Tuned.Pulses; i++)
        {
            ctx.Schedule(SimTime.FromSeconds(Tuned.FirstPulseSeconds + i * Tuned.AbilityPeriod), c =>
            {
                var now = c.CurrentTime;
                first ??= new SimulationContext.HitNumbers(BaseDamage(c, null), hero.CritChance(now) + CritChanceBonus, CritMultiplierAt(now));
                Pulse(c, target, rend, first.Value);
            }, Name);
        }
    }

    private void Pulse(SimulationContext ctx, EnemyTarget target, RendCast rend, SimulationContext.HitNumbers cast)
    {
        var targets = AreaTargets(ctx, target);
        if (targets.Count == 0) return;
        var falloff = targets.Count > AoeTargetThreshold ? Math.Sqrt(AoeTargetThreshold / targets.Count) : 1.0;
        var now = ctx.CurrentTime;
        foreach (var enemy in targets)
        {
            var hit = cast with
            {
                BaseDamage = cast.BaseDamage * falloff * Owner.DamageMultiplierAgainst(enemy, now),
                CritChance = cast.CritChance + Owner.CritChanceAgainst(enemy, now) - Owner.CritChance(now),
            };
            ctx.ApplyDamage(Owner, enemy, DamageLogId, TallyName, canCrit: true, _ => hit, onLanded: (c, dealt) => rend.Landed(c, enemy, dealt), snapshot: true);
        }
    }
}
