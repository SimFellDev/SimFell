using FellowshipSim.Core.Heroes.Mara;
using FellowshipSim.Core.Heroes.Mara.Abilities;
using FellowshipSim.Core.Overrides;

namespace FellowshipSim.Core.Customization.Legendaries;

public partial class VexirasVenom : Legendary
{
    public const int EffectId = 2364;
    public const string EffectName = "Vexira's Venom";
    private static readonly TallyName EffectTallyName = TallyName.Of(EffectName);

    public override void Bind(Hero hero)
    {
        if (hero is not Mara mara) return;
        var venom = new Venom(mara, Tuned);
        mara.PoisonDamageIds.Add(venom.DamageLogId);
        mara.Register(venom.Debuff);
        foreach (var finisher in new Ability?[] { mara.GetAbility<QueensFang>(), mara.GetAbility<ArachnidAssault>() })
        {
            if (finisher == null) continue;
            var own = finisher.TallyName;
            finisher.Hit += (in hit) =>
            {
                if (hit.IsCrit && hit.Amount > 0 && hit.AbilityTallyName == own && hit.AbilityGroup != null && hit.Target is { } target && hit.SimContext is { } ctx)
                {
                    venom.Add(ctx, target, Tuned.DamageToDotDamageMultiplier * hit.Amount);
                }
            };
        }
    }

    private sealed class Venom(Mara owner, Tuning tuned)
    {
        private readonly double _ticksPerVenom = tuned.Duration / tuned.TickInterval;

        private sealed class Instance
        {
            public double TickValue;
            public SimTime EndsAt;
            public PeriodicEffect? Effect;
        }

        private readonly Dictionary<EnemyTarget, Instance> _active = new();
        private SimulationContext? _fight;

        public int DamageLogId { get; } = LogIds.Effect(EffectId);

        public AuraDef Debuff { get; } = AuraDef.Effect(EffectName, EffectId);

        public void Add(SimulationContext ctx, EnemyTarget target, double damage)
        {
            if (_ticksPerVenom <= 0) return;
            if (_fight != ctx)
            {
                _fight = ctx;
                _active.Clear();
                ctx.EnemyDemising += (c, enemy) =>
                {
                    if (_active.GetValueOrDefault(enemy) is { Effect: { } dying }) dying.Stop(c);
                };
            }
            var now = ctx.CurrentTime;
            if (_active.TryGetValue(target, out var dot) && dot.EndsAt > now && dot.Effect is { IsActive: true, PeriodTimer: { IsActive: true } timer } running)
            {
                dot.TickValue = RefreshedTick(dot.TickValue, damage, (dot.EndsAt - now).TotalSeconds, (timer.DueTime - now).TotalSeconds, (now - running.LastTickTime).TotalSeconds,
                    tuned);
                dot.EndsAt = now + SimTime.FromSeconds(tuned.Duration);
                running.Refresh(ctx, tuned.Duration);
                target.Auras.Apply(Debuff, now);
                return;
            }
            var applied = new Instance { TickValue = damage / _ticksPerVenom, EndsAt = now + SimTime.FromSeconds(tuned.Duration) };
            _active[target] = applied;
            target.Auras.Apply(Debuff, now);
            applied.Effect = PeriodicEffect.BeginHasted(ctx, owner, EffectName, tuned.Duration, tuned.TickInterval, tickOnStart: false, partialFinalTick: true,
                (c, fraction) =>
                {
                    if (target.IsSleeping)
                    {
                        applied.Effect?.Stop(c);
                        return;
                    }
                    if (fraction < 1.0) fraction = Math.Min(1.0, fraction + (c.CurrentTime - applied.EndsAt).TotalSeconds / applied.Effect!.PeriodSecondsAt(c.CurrentTime));
                    c.ApplyDamage(owner, target, applied.TickValue * fraction, DamageLogId, EffectTallyName, canCrit: false, 0.0, 1.0);
                },
                (c, _) =>
                {
                    if (_active.GetValueOrDefault(target) != applied) return;
                    _active.Remove(target);
                    target.Auras.Remove(Debuff, c.CurrentTime);
                },
                damageLogId: DamageLogId, target: target, damageOverTime: true);
        }
    }

    public static double RefreshedTick(double tick, double damage, double left, double nextTick, double sinceTick, Tuning? tuned = null)
    {
        var values = tuned ?? Tunings.Default.Of<Tuning>();
        return (tick * TicksIn(left, nextTick, sinceTick, values) + damage) / TicksIn(values.Duration, nextTick, sinceTick, values);
    }

    private static double TicksIn(double seconds, double nextTick, double sinceTick, Tuning tuned) =>
        seconds >= nextTick ? 1.0 + (seconds - nextTick) / tuned.TickInterval : (seconds + sinceTick) / tuned.TickInterval;
}
