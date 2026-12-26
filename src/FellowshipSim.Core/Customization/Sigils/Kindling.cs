namespace FellowshipSim.Core.Customization.Sigils;

public partial class Kindling : Sigil
{
    public const int DamageEffectId = 104;
    public const double DurationSeconds = 9.0;
    public const double TickSeconds = 1.5;
    public static readonly ProcKey ProcKey = ProcKey.Of("kindling");

    public override int Id => SigilId;
    public override string Name => SigilName;

    private sealed class Burn
    {
        public SimTime EndsAt;
        public HastedTimer? NextTick;
        public ScheduledEvent? End;
        public bool Active;
    }

    public override void Bind(Hero hero)
    {
        var dot = new KindlingDot(hero, ForRank(Tuned.DotFlatDamageValueByRank));
        hero.DotDamageIds.Add(dot.DamageLogId);
        var rppm = new RealPpm(ProcKey, Tuned.SigilProcsPerMinute);
        var burning = new Dictionary<EnemyTarget, Burn>();
        SimulationContext? fight = null;

        void Tick(SimulationContext ctx, EnemyTarget target, Burn burn)
        {
            if (!burn.Active || ctx.CurrentTime > burn.EndsAt)
            {
                burn.NextTick?.Cancel();
                burn.NextTick = null;
                return;
            }
            if (!target.IsSleeping) dot.DealDamage(ctx, target);
        }

        void RunOut(SimulationContext ctx, EnemyTarget target, Burn burn)
        {
            if (!burn.Active) return;
            burn.Active = false;
            var fraction = burn.NextTick is { IsActive: true } timer ? timer.ElapsedBaseSeconds / Tuned.TickSeconds : 0.0;
            var elapsed = fraction * Tuned.TickSeconds / (1.0 + hero.GetHaste(ctx.CurrentTime));
            burn.NextTick?.Cancel();
            burn.NextTick = null;
            if (fraction <= 0 || elapsed < PeriodicEffect.MinHastedPartialTickSeconds - Tolerance.Comparison) return;
            fraction = Math.Min(fraction, 1.0);
            ctx.Schedule(SimTime.FromSeconds(AuraContainer.ExpiryLagSeconds), cc =>
            {
                if (target.IsSleeping) return;
                cc.CurrentTickFraction = fraction;
                try { dot.DealDamage(cc, target, damageMultiplier: fraction); }
                finally { cc.CurrentTickFraction = 1.0; }
            }, SigilName);
        }

        void Ignite(SimulationContext ctx, EnemyTarget target)
        {
            var now = ctx.CurrentTime;
            if (!burning.TryGetValue(target, out var burn) || !burn.Active)
            {
                burn = new Burn { Active = true };
                burning[target] = burn;
                var started = burn;
                burn.NextTick = HastedTimer.StartPeriod(ctx, hero, Tuned.TickSeconds, c => Tick(c, target, started), SigilName, dot.DamageLogId);
            }
            burn.End?.Cancel();
            burn.EndsAt = now + SimTime.FromSeconds(Tuned.DurationSeconds);
            var current = burn;
            burn.End = ctx.ScheduleAt(burn.EndsAt, c => RunOut(c, target, current), SigilName);
        }

        void Roll(SimulationContext ctx, EnemyTarget target)
        {
            if (fight != ctx)
            {
                fight = ctx;
                burning.Clear();
            }
            if (rppm.Roll(hero, ctx, target)) Ignite(ctx, target);
        }

        hero.OnDamageDealt += (in dmg) =>
        {
            if (dmg.Target is not { } target || dmg.SimContext is not { } ctx || hero.DotDamageIds.Contains(dmg.AbilityId)) return;
            Roll(ctx, target);
        };
        hero.OnHarmfulEffectApplied += Roll;
    }

    private sealed class KindlingDot : Ability
    {
        public KindlingDot(Hero owner, double coefficient) : base(owner, LogIds.Effect(DamageEffectId), SigilName)
        {
            BaseCoefficient = coefficient;
        }

        public override void Execute(SimulationContext ctx, EnemyTarget target) { }
    }
}
