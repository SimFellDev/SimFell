using System.Globalization;
using System.Text.RegularExpressions;
using FellowshipSim.Core.Customization.Gems;

namespace FellowshipSim.Core.Customization.Aspects;

public partial class AmethystSplinters : Aspect
{
    public const int DotEffectId = 101;
    public const string DotName = "Amethyst Splinter";
    private static readonly TallyName DotTallyName = TallyName.Of(DotName);
    public const double DurationSeconds = 8.0;
    public const double TickPeriodSeconds = 2.0;
    private double BaseTicks => Tuned.DurationSeconds / Tuned.TickPeriodSeconds;

    public override int Id => AspectId;
    public override string Name => AspectName;

    private sealed class Splinter
    {
        public double TickValue;
        public SimTime EndsAt;
        public PeriodicEffect? Effect;

        public void Begin(SimulationContext ctx, Hero hero, EnemyTarget target, int logId, Tuning tuned)
        {
            Effect = PeriodicEffect.BeginHasted(ctx, hero, DotName, tuned.DurationSeconds, tuned.TickPeriodSeconds, tickOnStart: false,
                partialFinalTick: true, (c, fraction) =>
                {
                    if (target.IsSleeping)
                    {
                        Effect?.Stop(c);
                        return;
                    }
                    c.ApplyDamage(hero, target, TickValue * fraction, logId, DotTallyName, canCrit: false, 0.0, 1.0);
                },
                damageLogId: logId, target: target, damageOverTime: true);
        }
    }

    public override void Bind(Hero hero)
    {
        if (BaseTicks <= 0) return;
        var share = ForRank(Tuned.DebuffDamagePercentageByRank);
        var logId = LogIds.Effect(DotEffectId);
        hero.DotDamageIds.Add(logId);
        var splinters = new Dictionary<EnemyTarget, Splinter>();
        SimulationContext? fight = null;

        hero.OnDied += ctx =>
        {
            if (fight != ctx) return;
            foreach (var splinter in splinters.Values) splinter.Effect?.Stop(ctx);
        };

        hero.OnDamageDealt += (in dmg) =>
        {
            if (!dmg.IsCrit || dmg.Target == null || dmg.Target.IsSleeping || dmg.SimContext == null || dmg.AbilityId == logId) return;
            var ctx = dmg.SimContext;
            var now = ctx.CurrentTime;
            if (fight != ctx)
            {
                fight = ctx;
                splinters.Clear();
                ctx.EnemyDemising += (c, enemy) =>
                {
                    if (splinters.TryGetValue(enemy, out var dying)) dying.Effect?.Stop(c);
                };
            }
            if (splinters.TryGetValue(dmg.Target, out var tracked) && tracked.EndsAt > now && tracked.Effect is { IsActive: true } running)
            {
                var left = tracked.TickValue * (tracked.EndsAt - now).TotalSeconds / Tuned.TickPeriodSeconds;
                tracked.TickValue = (left + dmg.Amount * share) / BaseTicks;
                tracked.EndsAt = now + SimTime.FromSeconds(Tuned.DurationSeconds);
                running.Refresh(ctx, Tuned.DurationSeconds);
                return;
            }
            splinters[dmg.Target] = tracked = new Splinter { TickValue = dmg.Amount * share / BaseTicks, EndsAt = now + SimTime.FromSeconds(Tuned.DurationSeconds) };
            tracked.Begin(ctx, hero, dmg.Target, logId, Tuned);
        };
        BindHeal(hero);
    }

    public const int HotEffectId = 100;

    private sealed class SplinterHeal : Ability
    {
        public SplinterHeal(Hero owner) : base(owner, HotEffectId, DotName) => HealLogId = LogIds.Effect(HotEffectId);

        public override void Execute(SimulationContext ctx, EnemyTarget target) { }
    }

    private sealed class HealSplinter
    {
        public double TickValue;
        public SimTime EndsAt;
        public PeriodicEffect? Effect;
    }

    private void BindHeal(Hero hero)
    {
        var share = ForRank(Tuned.BuffHealPercentageByRank);
        var heal = new SplinterHeal(hero);
        var splinters = new Dictionary<PartyMember, HealSplinter>();
        SimulationContext? fight = null;
        hero.OnHealingDone += (done, ability, member, ctx) =>
        {
            if (!done.IsCrit || ability == heal || member.Health.IsDead) return;
            if (fight != ctx)
            {
                fight = ctx;
                splinters.Clear();
            }
            var now = ctx.CurrentTime;
            var raw = done.Amount + done.Overheal;
            if (splinters.TryGetValue(member, out var tracked) && tracked.EndsAt > now && tracked.Effect is { IsActive: true } running)
            {
                var left = tracked.TickValue * (tracked.EndsAt - now).TotalSeconds / Tuned.TickPeriodSeconds;
                tracked.TickValue = (left + raw * share) / BaseTicks;
                tracked.EndsAt = now + SimTime.FromSeconds(Tuned.DurationSeconds);
                running.Refresh(ctx, Tuned.DurationSeconds);
                return;
            }
            var splinter = new HealSplinter { TickValue = raw * share / BaseTicks, EndsAt = now + SimTime.FromSeconds(Tuned.DurationSeconds) };
            splinters[member] = splinter;
            splinter.Effect = PeriodicEffect.BeginHasted(ctx, hero, DotName, Tuned.DurationSeconds, Tuned.TickPeriodSeconds, tickOnStart: false,
                partialFinalTick: true, (c, fraction) =>
                {
                    if (member.Health.IsDead)
                    {
                        splinter.Effect?.Stop(c);
                        return;
                    }
                    heal.HealAmount(c, member, splinter.TickValue * fraction, periodic: true);
                });
        };
    }
}
