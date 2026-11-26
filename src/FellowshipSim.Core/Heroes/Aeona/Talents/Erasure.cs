using FellowshipSim.Core.Heroes.Aeona.Abilities;

namespace FellowshipSim.Core.Heroes.Aeona.Talents;

/// <summary>
/// Talent 614: "Each time your Oblivion deals damage, it deals an additional 20% damage over 12 seconds, accumulatively."
/// Effect 2735 (preset Empty: no crit, no spread) on the enemy hit: <c>Constants.DamageMultiplier</c> of the hit's damage over
/// <see cref="TalentDuration"/> s, a tick every <c>Constants.TickInterval</c> s; a new hit's share joins the damage left and the
/// duration restarts. Its ticks relay as Oblivion's (combat logs, 3ZFzwxmn4JaYqR12 fight 1 and zgxBpVKw2m71cDdk fight 5, the
/// slices with the talent: 5,841 and 5,174 heals of 1970 at 1,683 and 1,673 paired Oblivion hits). The effect lasts
/// <see cref="TalentDuration"/> s from the last hit, its ticks hasted on one clock a new hit does not restart: a 14,005 hit at
/// 29.166 s ticks 700 four times, and the ticks after the hits at 34.077 and 34.976 s come at 34.978, 36.113 and 37.251 s,
/// 1.14 to 1.20 s apart from 30.337 s on (3ZFzwxmn4JaYqR12 fight 1). Each tick deals a quarter of the damage left at the last
/// hit, until none is left. UNVERIFIED: how a new hit's
/// share joins the damage left (the log's ticks after a second hit are 1.9 to 3.1 of the new share's quarter).
/// </summary>
public partial class Erasure : Talent
{
    public const int EffectId = 2735;

    public static int DamageLogId => LogIds.Effect(EffectId);

    public static readonly AuraDef Debuff = AuraDef.Effect(TalentName, EffectId, TalentDuration);

    public override string Name => TalentName;
    public override int Id => TalentId;

    private sealed class Pool
    {
        public double Left;
        public double PerTick;
        public PeriodicEffect? Effect;
    }

    public override void Bind(Hero hero)
    {
        var aeona = (Aeona)hero;
        var oblivion = aeona.Oblivion;
        var pools = new Dictionary<EnemyTarget, Pool>();
        SimulationContext? fight = null;
        int ticks = (int)Math.Round(TalentDuration / (double)Constants.TickInterval);
        aeona.DotDamageIds.Add(DamageLogId);
        oblivion.Landed += (ctx, target, dealt) =>
        {
            if (fight != ctx)
            {
                pools.Clear();
                fight = ctx;
            }
            if (!pools.TryGetValue(target, out var pool)) pools[target] = pool = new Pool();
            pool.Left += dealt * Constants.DamageMultiplier;
            pool.PerTick = pool.Left / ticks;
            target.Auras.Apply(Debuff, ctx.CurrentTime);
            if (pool.Effect != null && pool.Effect.Refresh(ctx, TalentDuration)) return;
            pool.Effect = PeriodicEffect.BeginHasted(ctx, aeona, TalentName, TalentDuration, Constants.TickInterval,
                tickOnStart: false, partialFinalTick: false, onTick: (c, _) =>
                {
                    double amount = Math.Min(pool.Left, pool.PerTick);
                    if (amount <= 0.5) return;
                    pool.Left -= amount;
                    if (target.IsSleeping) return;
                    double done = c.ApplyDamage(aeona, target, amount, DamageLogId, TalentName, canCrit: false, 0.0, 1.0, forcedCrit: false);
                    aeona.MassRelay(c, oblivion, done, Oblivion.Constants.DamageToHealModifier);
                }, damageLogId: DamageLogId, target: target);
        };
    }
}