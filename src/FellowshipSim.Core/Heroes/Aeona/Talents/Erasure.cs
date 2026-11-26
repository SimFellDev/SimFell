using FellowshipSim.Core.Heroes.Aeona.Abilities;

namespace FellowshipSim.Core.Heroes.Aeona.Talents;

/// <summary>
/// Talent 614: "Each time your Oblivion deals damage, it deals an additional 20% damage over 12 seconds, accumulatively."
/// Effect 2735 (preset Empty: no crit, no spread) on the enemy hit: <c>Constants.DamageMultiplier</c> of the hit's damage over
/// <see cref="TalentDuration"/> s, a tick every <c>Constants.TickInterval</c> s; a new hit's share joins the damage left and the
/// duration restarts. Its ticks relay as Oblivion's (combat logs, 3ZFzwxmn4JaYqR12 fight 1 and zgxBpVKw2m71cDdk fight 5, the
/// slices with the talent: 5,841 and 5,174 heals of 1970 at 1,683 and 1,673 paired Oblivion hits). The ticks are hasted: a
/// 14,005 hit at 29.166 s ticks 700 four times, 1.14 to 1.20 s apart (3ZFzwxmn4JaYqR12 fight 1). UNVERIFIED: how a new hit's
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
        public int TicksLeft;
        public int Chain;
    }

    public override void Bind(Hero hero)
    {
        var aeona = (Aeona)hero;
        var oblivion = aeona.Oblivion;
        var pools = new Dictionary<EnemyTarget, Pool>();
        SimulationContext? fight = null;
        int ticks = (int)Math.Round(TalentDuration / (double)Constants.TickInterval);
        oblivion.Landed += (ctx, target, dealt) =>
        {
            if (fight != ctx)
            {
                pools.Clear();
                fight = ctx;
            }
            if (!pools.TryGetValue(target, out var pool)) pools[target] = pool = new Pool();
            pool.Left += dealt * Constants.DamageMultiplier;
            pool.TicksLeft = ticks;
            int chain = ++pool.Chain;
            target.Auras.Apply(Debuff, ctx.CurrentTime);
            void Tick(SimulationContext c)
            {
                if (chain != pool.Chain || pool.TicksLeft <= 0) return;
                double amount = pool.Left / pool.TicksLeft;
                pool.Left -= amount;
                pool.TicksLeft--;
                if (!target.IsSleeping)
                {
                    double done = c.ApplyDamage(aeona, target, amount, DamageLogId, TalentName, canCrit: false, 0.0, 1.0, forcedCrit: false);
                    aeona.MassRelay(c, oblivion, done, Oblivion.Constants.DamageToHealModifier);
                }
                if (pool.TicksLeft > 0) c.Schedule(Period(c.CurrentTime), Tick, TalentName);
            }
            ctx.Schedule(Period(ctx.CurrentTime), Tick, TalentName);
        };
        SimTime Period(SimTime now) => SimTime.FromSeconds(Constants.TickInterval / (1.0 + aeona.GetHaste(now)));
    }
}
