using FellowshipSim.Core.Heroes.Aeona.Abilities;

namespace FellowshipSim.Core.Heroes.Aeona.Talents;

public partial class Erasure : Talent
{
    private static readonly TallyName TalentTallyName = TallyName.Of(TalentName);

    public const int EffectId = 2735;

    public const double MostSecondsLeft = 10000.0;

    public static int DamageLogId => LogIds.Effect(EffectId);

    public static readonly AuraDef Debuff = AuraDef.Effect(TalentName, EffectId, TalentDuration);

    public override string Name => TalentName;
    public override int Id => TalentId;

    private sealed class Pool
    {
        public double PerTick;
        public SimTime End;
        public PeriodicEffect? Effect;
    }

    public static double FreshTick(double added)
    {
        double duration = TalentDuration;
        double tickInterval = Constants.TickInterval;
        return added / (Math.Floor(duration / tickInterval) + duration % tickInterval / tickInterval);
    }

    public static double RefreshedTick(double perTick, double added, double secondsLeft, double periodLeft, double periodElapsed)
    {
        double duration = TalentDuration;
        double tickInterval = Constants.TickInterval;
        var secondsAfterPeriod = Math.Clamp(secondsLeft - periodLeft, 0.0, MostSecondsLeft);
        var share = secondsLeft >= periodLeft ? secondsAfterPeriod % tickInterval / tickInterval : (periodElapsed + secondsLeft) / tickInterval;
        var ticksLeft = Math.Ceiling(secondsAfterPeriod / tickInterval) + share + (share == 0 ? 1 : 0);
        return (ticksLeft * perTick + added) / (Math.Floor(duration / tickInterval) + (duration - periodLeft) % tickInterval / tickInterval);
    }

    public override void Bind(Hero hero)
    {
        var aeona = (Aeona)hero;
        var oblivion = aeona.Oblivion;
        var pools = new Dictionary<EnemyTarget, Pool>();
        SimulationContext? fight = null;
        aeona.DotDamageIds.Add(DamageLogId);
        oblivion.Landed += (ctx, target, dealt) =>
        {
            if (fight != ctx)
            {
                pools.Clear();
                fight = ctx;
            }
            if (!pools.TryGetValue(target, out var pool)) pools[target] = pool = new Pool();
            var now = ctx.CurrentTime;
            var added = dealt * Constants.DamageMultiplier;
            target.Auras.Apply(Debuff, now);
            if (pool.Effect is { IsActive: true } running && running.PeriodTimer is { } timer)
            {
                var secondsLeft = Math.Max(0.0, (pool.End - now).TotalSeconds);
                var periodLeft = Math.Max(0.0, (timer.DueTime - now).TotalSeconds);
                var periodStart = running.LastTickTime > running.Start ? running.LastTickTime : running.Start;
                var periodElapsed = (now - periodStart).TotalSeconds;
                var refreshed = RefreshedTick(pool.PerTick, added, secondsLeft, periodLeft, periodElapsed);
                if (running.Refresh(ctx, TalentDuration))
                {
                    pool.PerTick = refreshed;
                    pool.End = now + SimTime.FromSeconds(TalentDuration);
                    return;
                }
            }
            pool.PerTick = FreshTick(added);
            pool.End = now + SimTime.FromSeconds(TalentDuration);
            pool.Effect = PeriodicEffect.BeginHasted(ctx, aeona, TalentName, TalentDuration, Constants.TickInterval,
                tickOnStart: false, partialFinalTick: true, onTick: (c, fraction) =>
                {
                    if (target.IsSleeping) return;
                    var done = c.ApplyDamage(aeona, target, pool.PerTick * fraction, DamageLogId, TalentTallyName, canCrit: false, 0.0, 1.0, forcedCrit: false);
                    aeona.MassRelay(c, oblivion, done, Oblivion.Constants.DamageToHealModifier);
                }, damageLogId: DamageLogId, target: target);
        };
    }
}
