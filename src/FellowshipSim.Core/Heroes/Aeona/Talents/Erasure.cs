using FellowshipSim.Core.Heroes.Aeona.Abilities;

namespace FellowshipSim.Core.Heroes.Aeona.Talents;

/// <summary>
/// Talent 614: "Each time your Oblivion deals damage, it deals an additional 20% damage over 12 seconds, accumulatively."
/// Effect 2735 (preset Empty: no crit, no spread) on the enemy hit, from <c>Constants.DamageMultiplier</c> of the hit's damage
/// (ability 1958's graph: 0.2 × the hit's health change, into <c>CRBlueprintLibrary::CrAddToAndRecalculatePeriodicEffect</c>,
/// 0x14521C1D0 in the 26320967 shipping binary). That function writes the tick amount (<see cref="FreshTick"/>,
/// <see cref="RefreshedTick"/>). On an effect already on the enemy it restarts the <see cref="TalentDuration"/> s and leaves the
/// hasted period timer running. Ticks come every hasted <c>Constants.TickInterval</c> s to the end, with a partial last tick, so
/// Haste adds ticks. Its ticks relay as Oblivion's (combat logs, 3ZFzwxmn4JaYqR12 fight 1 and zgxBpVKw2m71cDdk fight 5, the
/// slices with the talent: 5,841 and 5,174 heals of 1970 at 1,683 and 1,673 paired Oblivion hits). Combat logs
/// (3ZFzwxmn4JaYqR12 fight 1): a 9,564 hit and an 8,344 hit at 69.572 and 70.543 s tick 773 seven times and 93 at the end,
/// 78.558 s; on enemy 13.1 the hits of 13,477, 14,760, 13,922, 15,374 and 12,612 at 94.152 to 102.372 s give ticks of 751,
/// 1,118, 1,489, 2,002 and 1,998 against 750.2, 1,118.3, 1,488.0, 2,005 and 1,998.3 from <see cref="RefreshedTick"/>.
/// </summary>
public partial class Erasure : Talent
{
    public const int EffectId = 2735;

    /// <summary>The longest time left the recalculation counts: 0x147C084C8 of the 26320967 shipping binary.</summary>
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

    /// <summary>
    /// The tick of a fresh application: <paramref name="added"/> / (⌊D/P⌋ + (D mod P)/P), D the duration and P the unhasted
    /// period (0x14521C992 to 0x14521C9DF).
    /// </summary>
    public static double FreshTick(double added)
    {
        double d = TalentDuration, p = Constants.TickInterval;
        return added / (Math.Floor(d / p) + d % p / p);
    }

    /// <summary>
    /// The tick after <paramref name="added"/> joins an effect ticking <paramref name="perTick"/> with
    /// <paramref name="secondsLeft"/> to its end, <paramref name="periodLeft"/> to its next tick and
    /// <paramref name="periodElapsed"/> since its last (real seconds on the hasted timer): (ticks left × tick + added) /
    /// (⌊D/P⌋ + ((D − periodLeft) mod P)/P). The ticks left, in unhasted periods P after the next tick: x = secondsLeft −
    /// periodLeft held in [0, <see cref="MostSecondsLeft"/>], ⌈x/P⌉ + (x mod P)/P, and 1 more when that share is 0; with the end
    /// before the next tick, (periodElapsed + secondsLeft)/P (0x14521C6B4 to 0x14521C782).
    /// </summary>
    public static double RefreshedTick(double perTick, double added, double secondsLeft, double periodLeft, double periodElapsed)
    {
        double d = TalentDuration, p = Constants.TickInterval;
        double x = Math.Clamp(secondsLeft - periodLeft, 0.0, MostSecondsLeft);
        double share = secondsLeft >= periodLeft ? x % p / p : (periodElapsed + secondsLeft) / p;
        double ticksLeft = Math.Ceiling(x / p) + share + (share == 0 ? 1 : 0);
        return (ticksLeft * perTick + added) / (Math.Floor(d / p) + (d - periodLeft) % p / p);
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
            double added = dealt * Constants.DamageMultiplier;
            target.Auras.Apply(Debuff, now);
            if (pool.Effect is { IsActive: true } running && running.PeriodTimer is { } timer)
            {
                double secondsLeft = Math.Max(0.0, (pool.End - now).TotalSeconds);
                double periodLeft = Math.Max(0.0, (timer.DueTime - now).TotalSeconds);
                var periodStart = running.LastTickTime > running.Start ? running.LastTickTime : running.Start;
                double periodElapsed = (now - periodStart).TotalSeconds;
                double refreshed = RefreshedTick(pool.PerTick, added, secondsLeft, periodLeft, periodElapsed);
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
                    double done = c.ApplyDamage(aeona, target, pool.PerTick * fraction, DamageLogId, TalentName, canCrit: false, 0.0, 1.0, forcedCrit: false);
                    aeona.MassRelay(c, oblivion, done, Oblivion.Constants.DamageToHealModifier);
                }, damageLogId: DamageLogId, target: target);
        };
    }
}
