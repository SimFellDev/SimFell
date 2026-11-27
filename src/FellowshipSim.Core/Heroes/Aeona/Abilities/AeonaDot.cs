namespace FellowshipSim.Core.Heroes.Aeona.Abilities;

/// <summary>
/// A damage over time of Aeona's (Echoes of Ruin, Entropy's Claim, Entropic Burst): one instance on each enemy, ticking every
/// hasted period times its period scaler until it runs out, with a partial final tick for the hasted progress left. Each
/// tick is a hit of the effect's log ID that crits and spreads, reported by <see cref="AeonaAbility.Dealt"/>. It is no action
/// an action list uses: its ability applies it. Each instance is a <see cref="PeriodicEffect.BeginHasted"/> damage over time
/// with the damage log ID and the enemy, so a replay takes each tick's time from the log.
/// </summary>
public class AeonaDot : AeonaAbility
{
    public AeonaDot(Aeona owner, int effectId, string name, double coefficient, double periodSeconds, double durationSeconds)
        : base(owner, LogIds.Effect(effectId), name)
    {
        BaseCoefficient = coefficient;
        PeriodSeconds = periodSeconds;
        DurationSeconds = durationSeconds;
        // Registered, so an action list names it (dot.echoes_of_ruin, dot.entropys_claim).
        Debuff = owner.Register(AuraDef.Effect(name, effectId, durationSeconds));
        owner.DotDamageIds.Add(DamageLogId);
    }

    /// <summary>Unhasted seconds between two ticks.</summary>
    public double PeriodSeconds { get; }

    /// <summary>The duration of one application, unless the application gives another.</summary>
    public double DurationSeconds { get; }

    /// <summary>The debuff on the enemy while the effect is on it. Action lists read it.</summary>
    public AuraDef Debuff { get; }

    /// <summary>
    /// The most of the time left a refresh adds to the new duration, as a share of the new duration: 0 for an effect with no
    /// <c>EffectLogic.CarryOverDuration</c> tag.
    /// </summary>
    public double CarryOverShare { get; init; }

    /// <summary>True for an effect with a tick at its application, before the first period.</summary>
    public bool TicksAtApplication { get; init; }

    /// <summary>Raised when the effect runs out on an enemy (not when it is taken off or the enemy dies).</summary>
    public event Action<SimulationContext, EnemyTarget>? Expired;

    private sealed class Instance(EnemyTarget target)
    {
        public EnemyTarget Target { get; } = target;
        public SimTime End;
        public PeriodicEffect? Effect;
        public double Multiplier = 1.0;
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

    /// <summary>The enemies the effect is on now.</summary>
    public IReadOnlyCollection<EnemyTarget> Targets(SimulationContext ctx)
    {
        SameFight(ctx);
        return _active.Keys;
    }

    /// <summary>Seconds left on <paramref name="target"/> (0 when the effect is not on it).</summary>
    public double Remaining(EnemyTarget target, SimulationContext ctx)
    {
        SameFight(ctx);
        return _active.TryGetValue(target, out var dot) ? Math.Max(0.0, (dot.End - ctx.CurrentTime).TotalSeconds) : 0.0;
    }

    /// <summary>
    /// Applies the effect to <paramref name="target"/> for <paramref name="durationSeconds"/> (its own when null), each tick
    /// times <paramref name="multiplier"/>, its period times <paramref name="periodScaler"/>. On an enemy that has it, the
    /// duration restarts (with the time left added, up to <see cref="CarryOverShare"/> of it), the ticks keep their timing, and the
    /// multiplier and period scaler are the new ones.
    /// </summary>
    public void Apply(SimulationContext ctx, EnemyTarget target, double? durationSeconds = null, double multiplier = 1.0,
        double periodScaler = 1.0)
    {
        SameFight(ctx);
        var now = ctx.CurrentTime;
        double duration = durationSeconds ?? DurationSeconds;
        if (_active.TryGetValue(target, out var dot))
        {
            double refreshed = duration + Math.Min(Math.Max(0.0, (dot.End - now).TotalSeconds), CarryOverShare * duration);
            if (dot.Effect is { } running && running.Refresh(ctx, refreshed))
            {
                dot.End = now + SimTime.FromSeconds(refreshed);
                dot.Multiplier = multiplier;
                if (periodScaler != dot.PeriodScaler)
                {
                    dot.PeriodScaler = periodScaler;
                    running.ChangePeriod(PeriodSeconds * periodScaler);
                }
                target.Auras.Apply(Debuff, now);
                return;
            }
        }
        else
        {
            Owner.TriggerHarmfulEffectApplied(ctx, target);
        }
        var fresh = new Instance(target) { End = now + SimTime.FromSeconds(duration), Multiplier = multiplier, PeriodScaler = periodScaler };
        _active[target] = fresh;
        target.Auras.Apply(Debuff, now);
        fresh.Effect = PeriodicEffect.BeginHasted(ctx, Owner, Name, duration, PeriodSeconds * periodScaler, tickOnStart: TicksAtApplication,
            partialFinalTick: true,
            (c, fraction) =>
            {
                if (!fresh.Target.IsSleeping) DealReported(c, fresh.Target, fraction * fresh.Multiplier);
            },
            (c, stopped) =>
            {
                if (_active.GetValueOrDefault(fresh.Target) != fresh) return;
                _active.Remove(fresh.Target);
                fresh.Target.Auras.Remove(Debuff, c.CurrentTime);
                if (!stopped) Expired?.Invoke(c, fresh.Target);
            },
            damageLogId: DamageLogId, target: target, damageOverTime: true);
    }

    /// <summary>
    /// Sets the period scaler of every instance on now: a running tick keeps the fraction of its period left
    /// (<see cref="PeriodicEffect.ChangePeriod"/>).
    /// </summary>
    public void SetPeriodScaler(SimulationContext ctx, double periodScaler)
    {
        SameFight(ctx);
        foreach (var dot in _active.Values)
        {
            if (dot.PeriodScaler == periodScaler || dot.Effect is not { IsActive: true } running) continue;
            dot.PeriodScaler = periodScaler;
            running.ChangePeriod(PeriodSeconds * periodScaler);
        }
    }

    /// <summary>Takes the effect off <paramref name="target"/>, with no partial tick.</summary>
    public void Remove(SimulationContext ctx, EnemyTarget target)
    {
        if (_active.GetValueOrDefault(target)?.Effect is { } effect) effect.Stop(ctx);
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target) { }
}
