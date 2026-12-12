namespace FellowshipSim.Core.Heroes.Vigour.Abilities;

public partial class Soulbrand : RuneAbility
{
    public const int DotEffectId = 1315;
    public const int RemnantEffectId = 2432;
    public static int DotLogId => LogIds.Effect(DotEffectId);
    public static int RemnantLogId => LogIds.Effect(RemnantEffectId);

    public static readonly AuraDef Debuff = AuraDef.Effect(AbilityName, DotEffectId, AbilityDuration);

    private sealed class Remnant : Ability
    {
        public Remnant(Vigour owner) : base(owner, RemnantEffectId, "Soulbrand: Remnant")
        {
            BaseCoefficient = Constants.BuffActiveAdditionalDirectDamageNumberOfTicks * Constants.IntellectDamageCoefficient;
            DamageLogId = RemnantLogId;
        }

        public override void Execute(SimulationContext ctx, EnemyTarget target) { }
    }

    private sealed class Tick : Ability
    {
        public Tick(Vigour owner) : base(owner, DotEffectId, AbilityName)
        {
            BaseCoefficient = Constants.IntellectDamageCoefficient;
            DamageLogId = DotLogId;
        }

        public override void Execute(SimulationContext ctx, EnemyTarget target) { }
    }

    private readonly record struct BrandState(PeriodicEffect Effect, double Power);

    private readonly Remnant _remnant;
    private readonly Tick _tick;

    private readonly Dictionary<EnemyTarget, BrandState> _brands = new();
    private SimulationContext? _fight;

    public double DurationMultiplier { get; set; } = 1.0;

    public double DurationSeconds => AbilityDuration * DurationMultiplier;

    public event Action<SimulationContext, EnemyTarget, double, double>? BrandedEnemyDied;

    public Soulbrand(Vigour owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        TargetedOffensive = true;
        CastTime = SimTime.FromSeconds(AbilityCastTime);
        _remnant = new Remnant(owner);
        _tick = new Tick(owner);
        owner.DotDamageIds.Add(DotLogId);
    }

    public void ResetState()
    {
        _fight = null;
        _brands.Clear();
    }

    private void SameFight(SimulationContext ctx)
    {
        if (_fight == ctx) return;
        _fight = ctx;
        _brands.Clear();
        ctx.EnemyDemising += (c, enemy) =>
        {
            if (!_brands.Remove(enemy, out var brand) || !brand.Effect.IsActive) return;
            var left = (brand.Effect.End - c.CurrentTime).TotalSeconds - AuraContainer.ExpiryLagSeconds;
            var ticksLeft = Math.Max(0.0, left) / brand.Effect.PeriodSecondsAt(c.CurrentTime);
            BrandedEnemyDied?.Invoke(c, enemy, ticksLeft, _tick.BaseDamage(c, enemy, brand.Power));
            brand.Effect.Stop(c);
        };
    }

    public bool Brands(EnemyTarget enemy) => _brands.TryGetValue(enemy, out var brand) && brand.Effect.IsActive;

    public void Extend(SimulationContext ctx, double seconds)
    {
        foreach (var (_, brand) in _brands)
        {
            if (!brand.Effect.IsActive) continue;
            var left = Math.Max(0.0, (brand.Effect.End - ctx.CurrentTime).TotalSeconds);
            brand.Effect.Refresh(ctx, Math.Min(left + seconds, DurationSeconds));
        }
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        SameFight(ctx);
        IReadOnlyList<EnemyTarget> candidates = target is { IsSleeping: false } ? [target] : [];
        var grandDesign = GrandDesignNow(ctx);
        if (grandDesign && ctx.ActiveEnemies.Count > 1)
        {
            var many = new List<EnemyTarget>(ctx.ActiveEnemies.Count + 1);
            if (target is { IsSleeping: false }) many.Add(target);
            foreach (var enemy in ctx.ActiveEnemies)
            {
                if (!many.Contains(enemy)) many.Add(enemy);
            }
            candidates = many;
        }
        var selected = ctx.Outcomes.SelectTargets(RemnantLogId, candidates, ctx);
        var struck = selected.Count > GrandDesignTargets ? selected.Take(GrandDesignTargets).ToList() : selected;
        PayRunes(ctx, grandDesign);
        var power = Power(ctx, grandDesign);
        foreach (var enemy in struck) Brand(ctx, enemy, power);
    }

    private void Brand(SimulationContext ctx, EnemyTarget enemy, double power)
    {
        _remnant.DealDamage(ctx, enemy, power);
        if (_brands.TryGetValue(enemy, out var old) && old.Effect.IsActive && old.Effect.Refresh(ctx, DurationSeconds))
        {
            _brands[enemy] = new(old.Effect, power);
            enemy.Auras.Apply(Debuff.WithDuration(DurationSeconds), ctx.CurrentTime);
            return;
        }
        old.Effect?.Stop(ctx);
        Owner.TriggerHarmfulEffectApplied(ctx, enemy);
        enemy.Auras.Apply(Debuff.WithDuration(DurationSeconds), ctx.CurrentTime);
        PeriodicEffect? effect = null;
        effect = PeriodicEffect.BeginHasted(ctx, Owner, AbilityName, DurationSeconds, AbilityPeriod, tickOnStart: false, partialFinalTick: true,
            onTick: (c, fraction) =>
            {
                if (enemy.IsSleeping) return;
                var brandPower = _brands.TryGetValue(enemy, out var brand) ? brand.Power : power;
                _tick.DealDamage(c, enemy, brandPower * fraction);
                Vigour.GainRunes(Constants.ResourceFractionGainPerTick * fraction, c);
                Vigour.GainMana(Constants.ManaGainPerTick * Vigour.HeroMaxMana * fraction, c);
            },
            onEnd: (c, _) =>
            {
                if (_brands.TryGetValue(enemy, out var brand) && brand.Effect == effect) _brands.Remove(enemy);
                enemy.Auras.Remove(Debuff, c.CurrentTime);
            },
            damageLogId: DotLogId, target: enemy, damageOverTime: true);
        _brands[enemy] = new(effect, power);
    }
}
