namespace FellowshipSim.Core.Heroes.Aeona.Abilities;

/// <summary>
/// A damage over time of Aeona's (Echoes of Ruin, Entropy's Claim, Entropic Burst): an instance on an enemy, ticking every
/// hasted period times its period scaler until it runs out, with a partial final tick for the hasted progress left. Each
/// tick is a hit of the effect's log ID that crits and spreads, reported by <see cref="AeonaAbility.Dealt"/>, times the
/// instance's stacks. It is no action an action list uses: its ability applies it. Each instance is a
/// <see cref="PeriodicEffect.BeginHasted"/> damage over time with the damage log ID and the enemy, so a replay takes each
/// tick's time from the log.
/// </summary>
public class AeonaDot : AeonaAbility
{
    public AeonaDot(Aeona owner, int effectId, string name, double coefficient, double periodSeconds, double durationSeconds,
        int maxStacks = 1)
        : base(owner, LogIds.Effect(effectId), name)
    {
        BaseCoefficient = coefficient;
        PeriodSeconds = periodSeconds;
        DurationSeconds = durationSeconds;
        MaxStacks = maxStacks;
        // Registered, so an action list names it (dot.echoes_of_ruin, dot.entropys_claim).
        Debuff = owner.Register(AuraDef.Effect(name, effectId, durationSeconds, maxStacks));
        owner.DotDamageIds.Add(DamageLogId);
    }

    /// <summary>Unhasted seconds between two ticks.</summary>
    public double PeriodSeconds { get; }

    /// <summary>The duration of one application, unless the application gives another.</summary>
    public double DurationSeconds { get; }

    /// <summary>The most stacks of one instance: each application to an enemy with the effect adds one, up to it.</summary>
    public int MaxStacks { get; }

    /// <summary>The debuff on the enemy while the effect is on it. Action lists read it.</summary>
    public AuraDef Debuff { get; }

    /// <summary>
    /// The most of the time left a refresh adds to the new duration, as a share of the new duration: 0 for an effect with no
    /// <c>EffectLogic.CarryOverDuration</c> tag.
    /// </summary>
    public double CarryOverShare { get; init; }

    /// <summary>True for an effect with a tick at its application, before the first period.</summary>
    public bool TicksAtApplication { get; init; }

    /// <summary>
    /// True for an effect whose applications on an enemy with it restart its period timer at one full hasted period, with
    /// the duration restarted and the stacks kept (Entropic Burst).
    /// </summary>
    public bool RestartsPeriodOnApplication { get; init; }

    /// <summary>
    /// True for an effect with no stacking rule: each application is an instance of its own, with its own ticks and its own
    /// removal (Entropy's Claim, effect 2603).
    /// </summary>
    public bool InstancePerApplication { get; init; }

    /// <summary>
    /// True for an effect that captures the hero's source values at its application, for every tick of the instance:
    /// Intellect, DamageScale, Expertise, crit chance and crit power (Entropic Burst, effect 2819). The target's values, the
    /// crit roll and the spread roll are each tick's. False for an effect that reads the hero's values at each tick.
    /// </summary>
    public bool SnapshotsSource
    {
        get => _snapshotsSource;
        init
        {
            _snapshotsSource = value;
            SnapshotsDamage = value;
        }
    }

    private readonly bool _snapshotsSource;

    /// <summary>
    /// Raised as an instance leaves an enemy: it runs out, the enemy dies or leaves combat, or it is taken off. The flag is
    /// true while the enemy leaves combat (<see cref="SimulationContext.EnemyDemising"/>).
    /// </summary>
    public event Action<SimulationContext, EnemyTarget, bool>? Removed;

    // The enemy leaving combat while its instances come off.
    private EnemyTarget? _leaving;

    private sealed class Instance(EnemyTarget target)
    {
        public EnemyTarget Target { get; } = target;
        public SimTime End;
        public PeriodicEffect? Effect;
        public double Multiplier = 1.0;
        public double PeriodScaler = 1.0;
        public int Stacks = 1;
        public double Intellect;
        public double DamageScale;
        public double Expertise;
        public double CritChance;
        public double CritMultiplier;
        /// <summary>True once a later application took its place with a period of its own: its end raises nothing.</summary>
        public bool Replaced;
    }

    // The latest instance on each enemy, and the instances of an InstancePerApplication effect a later one left running.
    private readonly Dictionary<EnemyTarget, Instance> _active = new();
    private readonly List<Instance> _earlier = new();
    private SimulationContext? _fight;
    private Instance? _ticking;

    private void SameFight(SimulationContext ctx)
    {
        if (_fight == ctx) return;
        _active.Clear();
        _earlier.Clear();
        ctx.EnemyDemising += (c, enemy) =>
        {
            var outer = _leaving;
            _leaving = enemy;
            try { Remove(c, enemy); }
            finally { _leaving = outer; }
        };
        _fight = ctx;
    }

    public bool IsOn(EnemyTarget? target, SimulationContext ctx)
    {
        if (target == null) return false;
        SameFight(ctx);
        return _active.ContainsKey(target);
    }

    /// <summary>The enemies the effect is on now.</summary>
    public IReadOnlyCollection<EnemyTarget> Targets(SimulationContext ctx)
    {
        SameFight(ctx);
        return _active.Keys;
    }

    /// <summary>Seconds left on <paramref name="target"/>, the longest of its instances (0 when the effect is not on it).</summary>
    public double Remaining(EnemyTarget target, SimulationContext ctx)
    {
        SameFight(ctx);
        if (!_active.TryGetValue(target, out var dot)) return 0.0;
        var end = dot.End;
        foreach (var earlier in _earlier)
        {
            if (earlier.Target == target && earlier.End > end) end = earlier.End;
        }
        return Math.Max(0.0, (end - ctx.CurrentTime).TotalSeconds);
    }

    /// <summary>The stacks of the latest instance on <paramref name="target"/> (0 when the effect is not on it).</summary>
    public int StacksOn(EnemyTarget target, SimulationContext ctx)
    {
        SameFight(ctx);
        return _active.TryGetValue(target, out var dot) ? dot.Stacks : 0;
    }

    /// <summary>The multiplier of each tick of the latest instance on <paramref name="target"/>, its stacks aside (0 when the effect is not on it).</summary>
    public double MultiplierOn(EnemyTarget target, SimulationContext ctx)
    {
        SameFight(ctx);
        return _active.TryGetValue(target, out var dot) ? dot.Multiplier : 0.0;
    }

    /// <summary>The instances on <paramref name="target"/>.</summary>
    public int InstancesOn(EnemyTarget target, SimulationContext ctx)
    {
        SameFight(ctx);
        if (!_active.ContainsKey(target)) return 0;
        int count = 1;
        foreach (var earlier in _earlier)
        {
            if (earlier.Target == target) count++;
        }
        return count;
    }

    /// <summary>
    /// Applies the effect to <paramref name="target"/> for <paramref name="durationSeconds"/> (its own when null), each tick
    /// times <paramref name="multiplier"/>, its period times <paramref name="periodScaler"/>. On an enemy that has it, an
    /// <see cref="InstancePerApplication"/> effect starts an instance beside the one there; a
    /// <see cref="RestartsPeriodOnApplication"/> effect starts the instance again with one stack more (up to
    /// <see cref="MaxStacks"/>); any other effect's duration restarts (with the time left added, up to
    /// <see cref="CarryOverShare"/> of it), the ticks keep their timing, and the multiplier and period scaler are the new ones.
    /// </summary>
    public void Apply(SimulationContext ctx, EnemyTarget target, double? durationSeconds = null, double multiplier = 1.0,
        double periodScaler = 1.0)
    {
        SameFight(ctx);
        var now = ctx.CurrentTime;
        double duration = durationSeconds ?? DurationSeconds;
        int stacks = 1;
        Instance? replaced = null;
        if (_active.TryGetValue(target, out var dot))
        {
            if (InstancePerApplication)
            {
                _earlier.Add(dot);
                Owner.TriggerHarmfulEffectApplied(ctx, target);
            }
            else if (RestartsPeriodOnApplication)
            {
                stacks = Math.Min(dot.Stacks + 1, MaxStacks);
                replaced = dot;
            }
            else
            {
                stacks = Math.Min(dot.Stacks + 1, MaxStacks);
                double refreshed = duration + Math.Min(Math.Max(0.0, (dot.End - now).TotalSeconds), CarryOverShare * duration);
                if (dot.Effect is { } running && running.Refresh(ctx, refreshed))
                {
                    dot.End = now + SimTime.FromSeconds(refreshed);
                    dot.Multiplier = multiplier;
                    dot.Stacks = stacks;
                    if (periodScaler != dot.PeriodScaler)
                    {
                        dot.PeriodScaler = periodScaler;
                        running.ChangePeriod(PeriodSeconds * periodScaler);
                    }
                    target.Auras.Apply(Debuff, now, setStacks: stacks);
                    return;
                }
            }
        }
        else
        {
            Owner.TriggerHarmfulEffectApplied(ctx, target);
        }
        var fresh = new Instance(target)
        {
            End = now + SimTime.FromSeconds(duration), Multiplier = multiplier, PeriodScaler = periodScaler, Stacks = stacks,
        };
        if (_snapshotsSource) Capture(ctx, fresh);
        _active[target] = fresh;
        if (replaced != null)
        {
            // The instance there ends with no partial tick and no removal: the new one has its stacks.
            replaced.Replaced = true;
            replaced.Effect?.Stop(ctx);
        }
        target.Auras.Apply(Debuff, now, setStacks: stacks);
        fresh.Effect = PeriodicEffect.BeginHasted(ctx, Owner, Name, duration, PeriodSeconds * periodScaler, tickOnStart: TicksAtApplication,
            partialFinalTick: true,
            (c, fraction) =>
            {
                if (fresh.Target.IsSleeping) return;
                double share = fraction * fresh.Multiplier * fresh.Stacks;
                if (!_snapshotsSource)
                {
                    DealReported(c, fresh.Target, share);
                    return;
                }
                var outer = _ticking;
                _ticking = fresh;
                try { DealReported(c, fresh.Target, SnapshotNumbers(c, fresh, share)); }
                finally { _ticking = outer; }
            },
            (c, stopped) => End(c, fresh),
            damageLogId: DamageLogId, target: target, damageOverTime: true);
    }

    // An instance's end: the debuff goes with the enemy's last instance, and every removal but a replaced one's is raised.
    private void End(SimulationContext ctx, Instance ended)
    {
        if (ended.Replaced) return;
        var target = ended.Target;
        if (_active.GetValueOrDefault(target) == ended)
        {
            _active.Remove(target);
            int earlier = _earlier.FindLastIndex(i => i.Target == target);
            if (earlier >= 0)
            {
                _active[target] = _earlier[earlier];
                _earlier.RemoveAt(earlier);
            }
            else target.Auras.Remove(Debuff, ctx.CurrentTime);
        }
        else if (!_earlier.Remove(ended)) return;
        Removed?.Invoke(ctx, target, _leaving == target);
    }

    // The hero's source values now, for every tick of a SnapshotsSource instance.
    private void Capture(SimulationContext ctx, Instance instance)
    {
        var now = ctx.CurrentTime;
        double hitCrit = 0.0;
        foreach (var bonus in HitCritChanceBonuses) hitCrit += bonus(ctx);
        instance.Intellect = ScalingStat(now);
        instance.DamageScale = DamageScaleFor(ctx);
        instance.Expertise = Owner.Expertise(now);
        instance.CritChance = Owner.CritChance(now) + CritChanceBonus + hitCrit;
        instance.CritMultiplier = CritMultiplierAt(now);
    }

    // A tick's numbers from the instance's source values and the target's now.
    private SimulationContext.HitNumbers SnapshotNumbers(SimulationContext ctx, Instance instance, double share)
    {
        var now = ctx.CurrentTime;
        var target = instance.Target;
        return new SimulationContext.HitNumbers(BaseDamage(ctx, target, share),
            instance.CritChance + Owner.CritChanceAgainst(target, now) - Owner.CritChance(now), instance.CritMultiplier);
    }

    /// <summary>
    /// A tick's damage before crit and spread: for the ticking instance of a <see cref="SnapshotsSource"/> effect, from the
    /// instance's Intellect, Expertise and DamageScale and the target's multipliers now.
    /// </summary>
    public override double BaseDamage(SimulationContext ctx, EnemyTarget? target, double damageMultiplier = 1.0)
    {
        if (!_snapshotsSource || _ticking is not { } instance) return base.BaseDamage(ctx, target, damageMultiplier);
        var now = ctx.CurrentTime;
        double expertiseAmp = ScalesWithExpertise ? 1.0 + instance.Expertise : 1.0;
        return BaseCoefficient * instance.Intellect * expertiseAmp * instance.DamageScale
               * Owner.DamageMultiplierAgainst(target, now) * Owner.AbilityDamageMultiplier(this, now) * DamageMultiplier
               * damageMultiplier;
    }

    /// <summary>
    /// Sets the period scaler of every instance on now: a running tick keeps the fraction of its period left
    /// (<see cref="PeriodicEffect.ChangePeriod"/>).
    /// </summary>
    public void SetPeriodScaler(SimulationContext ctx, double periodScaler)
    {
        SameFight(ctx);
        foreach (var dot in _active.Values) SetPeriodScaler(dot, periodScaler);
        foreach (var dot in _earlier) SetPeriodScaler(dot, periodScaler);
    }

    private void SetPeriodScaler(Instance dot, double periodScaler)
    {
        if (dot.PeriodScaler == periodScaler || dot.Effect is not { IsActive: true } running) return;
        dot.PeriodScaler = periodScaler;
        running.ChangePeriod(PeriodSeconds * periodScaler);
    }

    /// <summary>Takes every instance of the effect off <paramref name="target"/>, with no partial tick.</summary>
    public void Remove(SimulationContext ctx, EnemyTarget target)
    {
        for (int i = _earlier.Count - 1; i >= 0; i--)
        {
            if (i < _earlier.Count && _earlier[i].Target == target) _earlier[i].Effect?.Stop(ctx);
        }
        if (_active.GetValueOrDefault(target)?.Effect is { } effect) effect.Stop(ctx);
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target) { }
}
