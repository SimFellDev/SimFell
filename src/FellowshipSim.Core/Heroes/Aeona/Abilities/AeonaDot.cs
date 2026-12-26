namespace FellowshipSim.Core.Heroes.Aeona.Abilities;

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
        Debuff = owner.Register(AuraDef.Effect(name, effectId, durationSeconds, maxStacks));
        owner.DotDamageIds.Add(DamageLogId);
    }

    public double PeriodSeconds { get; }

    public double DurationSeconds { get; }

    public int MaxStacks { get; }

    public AuraDef Debuff { get; }

    public double CarryOverShare { get; init; }

    public bool TicksAtApplication { get; init; }

    public bool RestartsPeriodOnApplication { get; init; }

    public bool InstancePerApplication { get; init; }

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

    public event Action<SimulationContext, EnemyTarget, bool>? Removed;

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
        public bool Replaced;
    }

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

    public IReadOnlyCollection<EnemyTarget> Targets(SimulationContext ctx)
    {
        SameFight(ctx);
        return _active.Keys;
    }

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

    public int StacksOn(EnemyTarget target, SimulationContext ctx)
    {
        SameFight(ctx);
        return _active.TryGetValue(target, out var dot) ? dot.Stacks : 0;
    }

    public double MultiplierOn(EnemyTarget target, SimulationContext ctx)
    {
        SameFight(ctx);
        return _active.TryGetValue(target, out var dot) ? dot.Multiplier : 0.0;
    }

    public int InstancesOn(EnemyTarget target, SimulationContext ctx)
    {
        SameFight(ctx);
        if (!_active.ContainsKey(target)) return 0;
        var count = 1;
        foreach (var earlier in _earlier)
        {
            if (earlier.Target == target) count++;
        }
        return count;
    }

    public void Apply(SimulationContext ctx, EnemyTarget target, double? durationSeconds = null, double multiplier = 1.0,
        double periodScaler = 1.0)
    {
        SameFight(ctx);
        var now = ctx.CurrentTime;
        var duration = durationSeconds ?? DurationSeconds;
        if (duration <= 0) return;
        var stacks = 1;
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
                var refreshed = duration + Math.Min(Math.Max(0.0, (dot.End - now).TotalSeconds), CarryOverShare * duration);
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
            replaced.Replaced = true;
            replaced.Effect?.Stop(ctx);
        }
        target.Auras.Apply(Debuff, now, setStacks: stacks);
        fresh.Effect = PeriodicEffect.BeginHasted(ctx, Owner, Name, duration, PeriodSeconds * periodScaler, tickOnStart: TicksAtApplication,
            partialFinalTick: true,
            (c, fraction) =>
            {
                if (fresh.Target.IsSleeping) return;
                var share = fraction * fresh.Multiplier * fresh.Stacks;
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

    private void End(SimulationContext ctx, Instance ended)
    {
        if (ended.Replaced) return;
        var target = ended.Target;
        if (_active.GetValueOrDefault(target) == ended)
        {
            _active.Remove(target);
            var earlier = _earlier.FindLastIndex(i => i.Target == target);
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

    private void Capture(SimulationContext ctx, Instance instance)
    {
        var now = ctx.CurrentTime;
        var hitCrit = 0.0;
        foreach (var bonus in HitCritChanceBonuses) hitCrit += bonus(ctx);
        instance.Intellect = ScalingStat(now);
        instance.DamageScale = DamageScaleFor(ctx);
        instance.Expertise = Owner.Expertise(now);
        instance.CritChance = Owner.CritChance(now) + CritChanceBonus + hitCrit;
        instance.CritMultiplier = CritMultiplierAt(now);
    }

    private SimulationContext.HitNumbers SnapshotNumbers(SimulationContext ctx, Instance instance, double share)
    {
        var now = ctx.CurrentTime;
        var target = instance.Target;
        return new SimulationContext.HitNumbers(BaseDamage(ctx, target, share),
            instance.CritChance + Owner.CritChanceAgainst(target, now) - Owner.CritChance(now), instance.CritMultiplier);
    }

    public override double BaseDamage(SimulationContext ctx, EnemyTarget? target, double damageMultiplier = 1.0)
    {
        if (!_snapshotsSource || _ticking is not { } instance) return base.BaseDamage(ctx, target, damageMultiplier);
        var now = ctx.CurrentTime;
        var expertiseAmp = ScalesWithExpertise ? 1.0 + instance.Expertise : 1.0;
        return BaseCoefficient * instance.Intellect * expertiseAmp * instance.DamageScale
               * Owner.DamageMultiplierAgainst(target, now) * Owner.AbilityDamageMultiplier(this, now) * DamageMultiplier
               * damageMultiplier;
    }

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

    public void Remove(SimulationContext ctx, EnemyTarget target)
    {
        for (var i = _earlier.Count - 1; i >= 0; i--)
        {
            if (i < _earlier.Count && _earlier[i].Target == target) _earlier[i].Effect?.Stop(ctx);
        }
        if (_active.GetValueOrDefault(target)?.Effect is { } effect) effect.Stop(ctx);
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target) { }
}
