namespace FellowshipSim.Core.Heroes.Mara.Abilities;

public abstract class MaraDot : MaraAbility
{
    protected MaraDot(Mara owner, int effectId, string name, double coefficient, double periodSeconds, double durationSeconds)
        : base(owner, LogIds.Effect(effectId), name)
    {
        BaseCoefficient = coefficient;
        PeriodSeconds = periodSeconds;
        DurationSeconds = durationSeconds;
        Debuff = AuraDef.Effect(name, effectId);
    }

    public double PeriodSeconds { get; }

    public double DurationSeconds { get; }

    public AuraDef Debuff { get; }

    protected double RefreshCarryoverFraction { get; init; }

    protected bool DamageOverTime { get; init; }

    public event Action<SimulationContext, EnemyTarget>? Ticked;

    public event Action<SimulationContext, EnemyTarget>? Expired;

    public event Action<SimulationContext, EnemyTarget>? Removed;

    protected sealed class Instance(EnemyTarget target)
    {
        public EnemyTarget Target { get; } = target;
        public SimTime End;
        public PeriodicEffect? Effect;
        public double Multiplier = 1.0;
        public int Stacks = 1;
        public double PeriodScaler = 1.0;
    }

    private readonly Dictionary<EnemyTarget, Instance> _active = new();
    private SimulationContext? _fight;

    private void SameFight(SimulationContext ctx)
    {
        if (_fight == ctx) return;
        _active.Clear();
        ctx.EnemyDemising += (c, enemy) => Remove(c, enemy);
        _fight = ctx;
    }

    public bool IsOn(EnemyTarget? target, SimulationContext ctx)
    {
        if (target == null) return false;
        SameFight(ctx);
        return _active.ContainsKey(target);
    }

    public int ActiveCount(SimulationContext ctx)
    {
        SameFight(ctx);
        return _active.Count;
    }

    public IEnumerable<EnemyTarget> Targets(SimulationContext ctx)
    {
        SameFight(ctx);
        return _active.Keys;
    }

    protected Instance? Get(EnemyTarget target) => _active.GetValueOrDefault(target);

    public double Remaining(EnemyTarget target, SimulationContext ctx)
    {
        SameFight(ctx);
        return _active.TryGetValue(target, out var dot) ? Math.Max(0.0, (dot.End - ctx.CurrentTime).TotalSeconds) : 0.0;
    }

    protected double BasePeriod(Instance dot) => PeriodSeconds * dot.PeriodScaler;

    private void SetPeriodScaler(Instance dot, double scaler)
    {
        if (scaler == dot.PeriodScaler) return;
        dot.PeriodScaler = scaler;
        dot.Effect?.ChangePeriod(BasePeriod(dot));
    }

    protected Instance Apply(SimulationContext ctx, EnemyTarget target, double? durationSeconds = null, double periodScaler = 1.0)
    {
        SameFight(ctx);
        var now = ctx.CurrentTime;
        double duration = durationSeconds ?? DurationSeconds;
        if (_active.TryGetValue(target, out var dot))
        {
            double left = Math.Max(0.0, (dot.End - now).TotalSeconds);
            double refreshed = duration + Math.Min(left, duration * RefreshCarryoverFraction);
            if (dot.Effect is { } running && running.Refresh(ctx, refreshed))
            {
                dot.End = now + SimTime.FromSeconds(refreshed);
                SetPeriodScaler(dot, periodScaler);
                target.Auras.Apply(Debuff, now);
                return dot;
            }
        }

        var fresh = new Instance(target) { End = now + SimTime.FromSeconds(duration), PeriodScaler = periodScaler };
        _active[target] = fresh;
        target.Auras.Apply(Debuff, now);
        fresh.Effect = PeriodicEffect.BeginHasted(ctx, Owner, Name, duration, BasePeriod(fresh), tickOnStart: false, partialFinalTick: true,
            (c, fraction) => Tick(c, fresh, fraction),
            (c, stopped) => Ended(c, fresh, stopped),
            damageLogId: DamageLogId, target: target, damageOverTime: DamageOverTime);
        return fresh;
    }

    protected Instance ApplyStack(SimulationContext ctx, EnemyTarget target, int maxStacks)
    {
        SameFight(ctx);
        var before = Get(target);
        var dot = Apply(ctx, target);
        if (dot == before) dot.Stacks = Math.Min(maxStacks, dot.Stacks + 1);
        return dot;
    }

    public bool ConsumeStack(SimulationContext ctx, EnemyTarget target)
    {
        if (!IsOn(target, ctx)) return false;
        var dot = _active[target];
        if (--dot.Stacks <= 0) Remove(ctx, target);
        return true;
    }

    private void Tick(SimulationContext ctx, Instance dot, double fraction)
    {
        if (dot.Target.IsSleeping) return;
        DealTick(ctx, dot, fraction);
        Ticked?.Invoke(ctx, dot.Target);
    }

    private void Ended(SimulationContext ctx, Instance dot, bool stopped)
    {
        if (_active.GetValueOrDefault(dot.Target) != dot) return;
        _active.Remove(dot.Target);
        dot.Target.Auras.Remove(Debuff, ctx.CurrentTime);
        if (!stopped) Expired?.Invoke(ctx, dot.Target);
        Removed?.Invoke(ctx, dot.Target);
    }

    protected virtual void DealTick(SimulationContext ctx, Instance dot, double fraction) =>
        DealDamage(ctx, dot.Target, damageMultiplier: fraction * dot.Multiplier * dot.Stacks);

    public void Remove(SimulationContext ctx, EnemyTarget target)
    {
        if (_active.GetValueOrDefault(target)?.Effect is { } effect) effect.Stop(ctx);
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target) { }
}
