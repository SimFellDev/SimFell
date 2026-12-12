namespace FellowshipSim.Core.Heroes.Ardeos.Abilities;

public sealed class DotTracker
{
    private static readonly ulong HasteStats = AuraDef.MaskOf(StatType.Haste) | AuraDef.MaskOf(StatType.HasteRating);

    private readonly Ardeos _hero;
    private readonly List<DotInstance> _active = new();
    private readonly Dictionary<EnemyTarget, List<DotInstance>> _byTarget = new();
    private static readonly List<DotInstance> None = new();
    private SimulationContext? _fight;

    public DotTracker(Ardeos hero)
    {
        _hero = hero;
        hero.Auras.OnGained += (aura, _, now) => AuraChanged(aura, now);
        hero.Auras.OnRemoved += (aura, now) => AuraChanged(aura, now);
    }

    public List<Func<SimTime, double>> RateMultipliers { get; } = new();

    public HashSet<AuraId> RateAuraIds { get; } = new();

    public event Action<SimulationContext, DotInstance>? Applied;

    public event Action<SimulationContext, EnemyTarget, IReadOnlyList<DotInstance>>? EnemyDying;

    public IReadOnlyList<DotInstance> Active => _active;

    public double Rate(DamageOverTime effect, SimTime now)
    {
        var rate = effect.TicksScaleWithHaste ? 1.0 + _hero.GetHaste(now) : 1.0;
        foreach (var multiplier in RateMultipliers) rate *= multiplier(now);
        return rate;
    }

    public IEnumerable<EnemyTarget> Targets => _byTarget.Where(kv => kv.Value.Count > 0).Select(kv => kv.Key);

    public void TargetsInto(List<EnemyTarget> targets)
    {
        targets.Clear();
        foreach (var (target, on) in _byTarget)
        {
            if (on.Count > 0) targets.Add(target);
        }
    }

    public IReadOnlyList<DotInstance> On(EnemyTarget target)
    {
        if (ReferenceEquals(target.EffectTracker, this)) return (List<DotInstance>)target.TrackedEffects!;
        return _byTarget.TryGetValue(target, out var on) ? on : None;
    }

    public IEnumerable<DotInstance> On(EnemyTarget target, DamageOverTime effect) => On(target).Where(d => d.Effect == effect);

    public bool Has(EnemyTarget target, DamageOverTime effect) => Count(target, effect) > 0;

    public int Count(EnemyTarget target, DamageOverTime effect)
    {
        var on = On(target);
        var count = 0;
        for (var i = 0; i < on.Count; i++)
        {
            if (on[i].Effect == effect) count++;
        }
        return count;
    }

    public DotInstance Apply(SimulationContext ctx, DamageOverTime effect, EnemyTarget target, double pool = 0.0, int stacks = 1,
        double cinderScale = 1.0)
    {
        Begin(ctx);
        var now = ctx.CurrentTime;
        var dot = effect.Stacking == DotStacking.Concurrent ? null : On(target).FirstOrDefault(d => d.Effect == effect);
        var duration = effect.Duration;
        if (dot != null) duration += Math.Min(dot.RemainingSeconds(now), effect.RefreshCarryoverFraction * effect.Duration);
        if (dot != null)
        {
            Advance(dot, now);
            if (effect.Stacking == DotStacking.Accumulate)
            {
                var ticksLeft = dot.RemainingSeconds(now) / effect.BasePeriod;
                dot.TickAmount = (dot.TickAmount * ticksLeft + pool) / effect.BaseTicks;
            }
            if (effect.Stacking == DotStacking.Stacking) dot.Stacks = Math.Min(effect.MaxStacks, dot.Stacks + stacks);
        }
        else
        {
            dot = new DotInstance(effect, target, now)
            {
                TickAmount = pool / effect.BaseTicks, Stacks = Math.Min(effect.MaxStacks, stacks), Rate = Rate(effect, now),
            };
            _active.Add(dot);
            var on = (List<DotInstance>)On(target);
            if (ReferenceEquals(on, None))
            {
                _byTarget[target] = on = new List<DotInstance>();
                (target.EffectTracker, target.TrackedEffects) = (this, on);
            }
            on.Add(dot);
        }
        dot.CinderScale = cinderScale;
        dot.FullDurationSeconds = duration;
        dot.ExpiresAt = now + SimTime.FromSeconds(duration + AuraContainer.ExpiryLagSeconds);
        Schedule(ctx, dot);
        UpdateDebuff(effect, target, now);
        Applied?.Invoke(ctx, dot);
        return dot;
    }

    public void Extend(SimulationContext ctx, DotInstance dot, double seconds, double maxRemainingSeconds = double.PositiveInfinity)
    {
        if (!dot.IsActive || seconds <= 0) return;
        var now = ctx.CurrentTime;
        var remaining = Math.Min(dot.RemainingSeconds(now) + seconds, maxRemainingSeconds + AuraContainer.ExpiryLagSeconds);
        if (remaining <= dot.RemainingSeconds(now)) return;
        Advance(dot, now);
        dot.ExpiresAt = now + SimTime.FromSeconds(remaining);
        Schedule(ctx, dot);
    }

    public void Reset()
    {
        foreach (var dot in _active)
        {
            dot.IsActive = false;
            dot.Event?.Cancel();
        }
        _active.Clear();
        foreach (var target in _byTarget.Keys)
        {
            if (ReferenceEquals(target.EffectTracker, this)) (target.EffectTracker, target.TrackedEffects) = (null, null);
        }
        _byTarget.Clear();
        _fight = null;
    }

    private void Begin(SimulationContext ctx)
    {
        if (_fight == ctx) return;
        Reset();
        _fight = ctx;
        ctx.EnemyDemising += EnemyDemising;
    }

    private void EnemyDemising(SimulationContext ctx, EnemyTarget enemy)
    {
        if (_fight != ctx) return;
        var on = On(enemy).ToList();
        if (on.Count == 0) return;
        EnemyDying?.Invoke(ctx, enemy, on);
        foreach (var dot in on) End(ctx, dot);
    }

    private void AuraChanged(Aura aura, SimTime now)
    {
        if (_fight == null || _active.Count == 0) return;
        if (!aura.Def.Changes(HasteStats) && !RateAuraIds.Contains(aura.Id)) return;
        foreach (var dot in _active)
        {
            var rate = Rate(dot.Effect, now);
            if (Math.Abs(dot.Rate - rate) < Tolerance.Change) continue;
            Advance(dot, now);
            dot.Rate = rate;
            Schedule(_fight, dot);
        }
    }

    private static void Advance(DotInstance dot, SimTime now)
    {
        if (now <= dot.LastUpdate) return;
        dot.Progress += (now - dot.LastUpdate).TotalSeconds * dot.Rate;
        dot.LastUpdate = now;
    }

    private void Schedule(SimulationContext ctx, DotInstance dot)
    {
        var toTick = Math.Max(0.0, dot.Effect.BasePeriod - dot.Progress) / dot.Rate;
        var tickAt = dot.LastUpdate + SimTime.FromSeconds(toTick);
        var ticks = tickAt < dot.ExpiresAt;
        var time = ticks ? tickAt : dot.ExpiresAt;
        var action = ticks ? dot.TickAction ??= c => TickDue(c, dot) : dot.ExpireAction ??= c => Expire(c, dot);
        if (dot.Event is { } scheduledEvent && ctx.Reschedule(ref scheduledEvent, time, action))
        {
            dot.Event = scheduledEvent;
            return;
        }
        dot.Event = ctx.ScheduleAt(time, action, dot.Effect.Name);
    }

    private void TickDue(SimulationContext ctx, DotInstance dot)
    {
        if (!dot.IsActive) return;
        var now = ctx.CurrentTime;
        Advance(dot, now);
        dot.Progress = 0.0;
        dot.LastTickAt = now;
        dot.Effect.Tick(ctx, dot, 1.0);
        if (dot.IsActive) Schedule(ctx, dot);
    }

    private void Expire(SimulationContext ctx, DotInstance dot)
    {
        if (!dot.IsActive) return;
        var now = ctx.CurrentTime;
        Advance(dot, now);
        var fraction = Math.Min(1.0, dot.Progress / dot.Effect.BasePeriod);
        if (dot.Effect.PartialFinalTick && fraction > 0 && (now - dot.LastTickAt).TotalSeconds >= PeriodicEffect.MinHastedPartialTickSeconds - Tolerance.Comparison)
        {
            dot.Effect.Tick(ctx, dot, fraction);
        }
        End(ctx, dot);
    }

    private void End(SimulationContext ctx, DotInstance dot)
    {
        if (!dot.IsActive) return;
        dot.IsActive = false;
        dot.Event?.Cancel();
        _active.Remove(dot);
        ((List<DotInstance>)On(dot.Target)).Remove(dot);
        UpdateDebuff(dot.Effect, dot.Target, ctx.CurrentTime);
    }

    private void UpdateDebuff(DamageOverTime effect, EnemyTarget target, SimTime now)
    {
        var on = On(target);
        var stacks = 0;
        for (var i = 0; i < on.Count; i++)
        {
            if (on[i].Effect == effect) stacks += on[i].Stacks;
        }
        if (stacks == 0) target.Auras.Remove(effect.Debuff, now);
        else target.Auras.Apply(effect.Debuff, now, setStacks: stacks);
    }
}
