namespace FellowshipSim.Core.Heroes.Ardeos.Abilities;

public partial class Detonate : ArdeosAbility
{
    public double CinderCost => Ardeos.Tuned.CindersPerBurningEmber;
    public const double FirstHitSeconds = 0.1;

    public List<AuraDef> FreeCastBuffs { get; } = new();

    public const double GlobalCooldown = 31.0 / 30.0;

    public const double GlobalCooldownWithLegendary = 29.0 / 30.0;

    public Detonate(Ardeos owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        GlobalCooldownSeconds = Tunings.Of<Tuning>().GlobalCooldown;
        GlobalCooldownScalesWithHaste = AbilityGlobalCooldownScalesWithHaste;
    }

    private readonly List<EnemyTarget> _targets = new();

    private AuraDef? FreeCastBuff(SimTime now)
    {
        foreach (var buff in FreeCastBuffs)
        {
            if (Owner.Auras.HasAura(buff, now)) return buff;
        }
        return null;
    }

    public void ModifyGlobalCooldownFromStrandOfEternity() => GlobalCooldownSeconds = Tuned.GlobalCooldownWithLegendary;

    protected override bool CanCast(SimulationContext ctx, bool explain, out CastRefusal refusal)
    {
        if (FreeCastBuff(ctx.CurrentTime) == null && Owner.ResourceAmount(Ardeos.Cinders) < CinderCost - Tolerance.Comparison)
        {
            refusal = new(CastRefusalKind.Requirement, explain ? $"{Name} needs a Burning Ember ({Owner.ResourceAmount(Ardeos.Cinders):0.#} Cinders)" : null);
            return false;
        }
        return base.CanCast(ctx, explain, out refusal);
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        var now = ctx.CurrentTime;
        if (FreeCastBuff(now) is { } free) Owner.Auras.ConsumeStack(free, now);
        else Owner.SpendResource(Ardeos.Cinders, CinderCost, ctx);

        var dots = Ardeos.Dots;
        dots.TargetsInto(_targets);
        foreach (var enemy in _targets)
        {
            var perSecond = 0.0;
            var on = dots.On(enemy);
            for (var i = 0; i < on.Count; i++) perSecond += on[i].Effect.DamagePerSecond(ctx, on[i]);
            var damage = perSecond * Tuned.DotDamageSampleDuration / Tuned.NumHitsPerTarget * CastDamageMultiplier;
            if (damage <= 0) continue;
            var critChance = Owner.CritChanceAgainst(enemy, now) + CritChanceBonus + (CurrentCast?.CritChance ?? 0.0);
            var critMultiplier = CritMultiplierAt(now);
            for (var i = 0; i < Tuned.NumHitsPerTarget; i++)
            {
                ctx.Schedule(SimTime.FromSeconds(Tuned.FirstHitSeconds + i * Tuned.BetweenHitDelay), c =>
                {
                    if (!enemy.IsSleeping) c.ApplyDamage(Owner, enemy, damage, DamageLogId, TallyName, canCrit: true, critChance, critMultiplier);
                }, Name);
            }
        }
    }
}
