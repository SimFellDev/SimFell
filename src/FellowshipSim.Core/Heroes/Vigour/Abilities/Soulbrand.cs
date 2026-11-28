namespace FellowshipSim.Core.Heroes.Vigour.Abilities;

/// <summary>
/// Ability 994: "Apply a searing rune to target enemy, instantly dealing (905.7% of Intellect) magic damage to them, plus an
/// additional (301.9% of Intellect) magic damage every 3 seconds over 24 seconds. Soulbrand generates 30% of a Radiant Rune
/// and 1% Maximum Mana over its duration." Cast 1.2 s (hasted), 1 Radiant Rune; a Grand Design brands up to 4 enemies
/// (<see cref="RuneAbility"/>). The instant damage is effect 2432 Soulbrand: Remnant (1002432) and the ticks effect 1315
/// (1001315). Combat logs (1cAfr4DvZKzMqV76 fight 10 @ 28.363): each application, the first on an enemy among them, deals its
/// Remnant at once; the ticks crit.
/// </summary>
public partial class Soulbrand : RuneAbility
{
    public const int DotEffectId = 1315;
    public const int RemnantEffectId = 2432;
    public static int DotLogId => LogIds.Effect(DotEffectId);
    public static int RemnantLogId => LogIds.Effect(RemnantEffectId);

    /// <summary>Effect 1315 on the enemy while the brand ticks.</summary>
    public static readonly AuraDef Debuff = AuraDef.Effect(AbilityName, DotEffectId, AbilityDuration);

    /// <summary>The instant damage, logged under effect 2432.</summary>
    private sealed class Remnant : Ability
    {
        public Remnant(Vigour owner) : base(owner, RemnantEffectId, "Soulbrand: Remnant")
        {
            // "instantly dealing (905.7% of Intellect)": tuning BuffActiveAdditionalDirectDamage.NumberOfTicks (3) ticks of the brand.
            BaseCoefficient = Constants.BuffActiveAdditionalDirectDamageNumberOfTicks * Constants.IntellectDamageCoefficient;
            DamageLogId = RemnantLogId;
        }

        public override void Execute(SimulationContext ctx, EnemyTarget target) { }
    }

    /// <summary>A tick of the brand, logged under effect 1315.</summary>
    private sealed class Tick : Ability
    {
        public Tick(Vigour owner) : base(owner, DotEffectId, AbilityName)
        {
            BaseCoefficient = Constants.IntellectDamageCoefficient;
            DamageLogId = DotLogId;
        }

        public override void Execute(SimulationContext ctx, EnemyTarget target) { }
    }

    private readonly Remnant _remnant;
    private readonly Tick _tick;

    /// <summary>The brand on each enemy: its effect and the cast's power.</summary>
    private readonly Dictionary<EnemyTarget, (PeriodicEffect Effect, double Power)> _brands = new();
    private SimulationContext? _fight;

    /// <summary>Multiplier on the brand's duration (Runic Revelations).</summary>
    public double DurationMultiplier { get; set; } = 1.0;

    public double DurationSeconds => AbilityDuration * DurationMultiplier;

    /// <summary>Raised as a brand's enemy dies with the brand ticking, with the brand's ticks left and the damage a tick deals (Ruptured Soul).</summary>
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
            // The ticks left to the brand's nominal end (its End less the expiry lag), at the hasted period now, the partial
            // last one its share.
            double left = (brand.Effect.End - c.CurrentTime).TotalSeconds - AuraContainer.ExpiryLagSeconds;
            double ticksLeft = Math.Max(0.0, left) / brand.Effect.PeriodSecondsAt(c.CurrentTime);
            BrandedEnemyDied?.Invoke(c, enemy, ticksLeft, _tick.BaseDamage(c, enemy, brand.Power));
            brand.Effect.Stop(c);
        };
    }

    /// <summary>True when <paramref name="enemy"/> has the brand now.</summary>
    public bool Brands(EnemyTarget enemy) => _brands.TryGetValue(enemy, out var b) && b.Effect.IsActive;

    /// <summary>Adds <paramref name="seconds"/> to each brand, up to its full duration (Enlightened Soul).</summary>
    public void Extend(SimulationContext ctx, double seconds)
    {
        foreach (var (_, brand) in _brands)
        {
            if (!brand.Effect.IsActive) continue;
            double left = Math.Max(0.0, (brand.Effect.End - ctx.CurrentTime).TotalSeconds);
            brand.Effect.Refresh(ctx, Math.Min(left + seconds, DurationSeconds));
        }
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        SameFight(ctx);
        IReadOnlyList<EnemyTarget> candidates = target is { IsSleeping: false } ? [target] : [];
        bool grandDesign = GrandDesignNow(ctx);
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
        // An exact replay brands the enemies of the log's Remnant hits of the cast. The Grand Design takes the first
        // GrandDesignTargets of the enemies the outcome source keeps, so free dice fills its slots with the enemies the
        // player was fighting.
        var selected = ctx.Outcomes.SelectTargets(RemnantLogId, candidates, ctx);
        var struck = selected.Count > GrandDesignTargets ? selected.Take(GrandDesignTargets).ToList() : selected;
        PayRunes(ctx, grandDesign);
        double power = Power(ctx, grandDesign);
        foreach (var enemy in struck) Brand(ctx, enemy, power);
    }

    private void Brand(SimulationContext ctx, EnemyTarget enemy, double power)
    {
        _remnant.DealDamage(ctx, enemy, power);
        if (_brands.TryGetValue(enemy, out var old) && old.Effect.IsActive && old.Effect.Refresh(ctx, DurationSeconds))
        {
            _brands[enemy] = (old.Effect, power);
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
                double p = _brands.TryGetValue(enemy, out var b) ? b.Power : power;
                _tick.DealDamage(c, enemy, p * fraction);
                // "generates 30% of a Radiant Rune and 1% Maximum Mana over its duration": tuning ResourceFractionGainPerTick
                // and ManaGainPerTick, by the tick's fraction.
                Vigour.GainRunes(Constants.ResourceFractionGainPerTick * fraction, c);
                Vigour.GainMana(Constants.ManaGainPerTick * Vigour.HeroMaxMana * fraction, c);
            },
            onEnd: (c, _) =>
            {
                if (_brands.TryGetValue(enemy, out var b) && b.Effect == effect) _brands.Remove(enemy);
                enemy.Auras.Remove(Debuff, c.CurrentTime);
            },
            damageLogId: DotLogId, target: enemy, damageOverTime: true);
        _brands[enemy] = (effect, power);
    }
}
