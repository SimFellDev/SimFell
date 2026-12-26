namespace FellowshipSim.Core.Heroes.Xavian.Abilities;

public sealed class XavianDot(Xavian owner, int effectId, string name, double periodSeconds, double durationSeconds)
{
    public int DamageLogId { get; } = LogIds.Effect(effectId);
    public string Name { get; } = name;
    public TallyName TallyName { get; } = TallyName.Of(name);
    public double PeriodSeconds { get; } = periodSeconds;
    public double DurationSeconds { get; } = durationSeconds;

    public AuraDef Debuff { get; } = AuraDef.Effect(name, effectId, durationSeconds);

    private sealed class Instance(EnemyTarget target)
    {
        public EnemyTarget Target { get; } = target;
        public SimTime End;
        public double PerTick;
        public PeriodicEffect? Effect;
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

    public void Apply(SimulationContext ctx, EnemyTarget target, double damage)
    {
        if (damage <= 0 || DurationSeconds <= 0) return;
        SameFight(ctx);
        var now = ctx.CurrentTime;
        var ticksPerDuration = DurationSeconds / PeriodSeconds;
        var left = 0.0;
        if (_active.TryGetValue(target, out var old))
        {
            left = Math.Max(0.0, (old.End - now).TotalSeconds) / PeriodSeconds * old.PerTick;
            if (old.Effect != null && old.Effect.Refresh(ctx, DurationSeconds))
            {
                old.PerTick = (damage + left) / ticksPerDuration;
                old.End = now + SimTime.FromSeconds(DurationSeconds);
                target.Auras.Apply(Debuff, now);
                return;
            }
            _active.Remove(target);
            old.Effect?.Stop(ctx);
        }
        else
        {
            owner.TriggerHarmfulEffectApplied(ctx, target);
        }
        var dot = new Instance(target) { End = now + SimTime.FromSeconds(DurationSeconds), PerTick = (damage + left) / ticksPerDuration };
        _active[target] = dot;
        target.Auras.Apply(Debuff, now);
        dot.Effect = PeriodicEffect.BeginHasted(ctx, owner, Name, DurationSeconds, PeriodSeconds, tickOnStart: false, partialFinalTick: true,
            onTick: (c, fraction) =>
            {
                if (dot.Target.IsSleeping) return;
                c.ApplyDamage(owner, dot.Target, dot.PerTick * fraction, DamageLogId, TallyName, canCrit: false, 0.0, 1.0, forcedCrit: false);
            },
            onEnd: (c, _) =>
            {
                if (_active.GetValueOrDefault(dot.Target) != dot) return;
                _active.Remove(dot.Target);
                dot.Target.Auras.Remove(Debuff, c.CurrentTime);
            },
            damageLogId: DamageLogId, target: target, damageOverTime: true);
    }

    private void Remove(SimulationContext ctx, EnemyTarget target)
    {
        if (!_active.Remove(target, out var dot)) return;
        dot.Effect?.Stop(ctx);
        target.Auras.Remove(Debuff, ctx.CurrentTime);
    }
}
