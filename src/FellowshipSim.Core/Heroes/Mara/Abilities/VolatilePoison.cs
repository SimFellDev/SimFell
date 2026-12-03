namespace FellowshipSim.Core.Heroes.Mara.Abilities;

public class VolatilePoison : MaraAbility
{
    public const int EffectId = 1731;
    public const int EruptionEffectId = 1730;
    public const string EffectName = "Volatile Poison";
    public const double TickCoefficient = 0.312;
    public const int BaseTicks = 6;
    public const double EruptionCoefficient = 1.248;
    public const double MinDurationSeconds = 6.0;
    public const double MaxDurationSeconds = 8.0;
    public const double EruptionMaxDelaySeconds = 0.2;

    public static readonly AuraDef Debuff = AuraDef.Effect(EffectName, EffectId);

    private readonly Eruption _eruption;
    private readonly Dictionary<EnemyTarget, PeriodicEffect> _active = new();
    private SimulationContext? _fight;

    public VolatilePoison(Mara owner) : base(owner, LogIds.Effect(EffectId), EffectName)
    {
        BaseCoefficient = TickCoefficient;
        HasCreepingDeath = true;
        _eruption = new Eruption(owner);
    }

    public void ApplyTo(SimulationContext ctx, EnemyTarget target)
    {
        if (_fight != ctx)
        {
            _active.Clear();
            _fight = ctx;
            ctx.EnemyDemising += (c, enemy) =>
            {
                if (_active.GetValueOrDefault(enemy) is { } dying) dying.Stop(c);
            };
        }
        double duration = ctx.Outcomes.RollDuration(new EffectDurationRequest(Owner, target, DamageLogId, MinDurationSeconds, MaxDurationSeconds), ctx);
        double period = duration / BaseTicks;
        target.Auras.Apply(Debuff, ctx.CurrentTime);
        if (_active.GetValueOrDefault(target) is { IsActive: true } running && running.Refresh(ctx, duration))
        {
            running.ChangePeriod(period);
            return;
        }
        PeriodicEffect? poison = null;
        poison = PeriodicEffect.BeginHasted(ctx, Owner, Name, duration, period, tickOnStart: false, partialFinalTick: true,
            (c, fraction) =>
            {
                if (target.IsSleeping)
                {
                    poison?.Stop(c);
                    return;
                }
                if (fraction < 1.0)
                {
                    double runOutAgo = (c.CurrentTime - poison!.End).TotalSeconds + AuraContainer.ExpiryLagSeconds;
                    fraction = Math.Min(1.0, fraction + runOutAgo / poison.PeriodSecondsAt(c.CurrentTime));
                }
                DealDamage(c, target, damageMultiplier: fraction);
            },
            (c, stopped) =>
            {
                if (_active.GetValueOrDefault(target) == poison)
                {
                    _active.Remove(target);
                    target.Auras.Remove(Debuff, c.CurrentTime);
                }
                if (stopped) return;
                c.Schedule(SimTime.FromSeconds(c.Outcomes.RollDelay(EruptionMaxDelaySeconds, c)), cc =>
                {
                    if (!target.IsSleeping) _eruption.DealDamage(cc, target);
                }, "Volatile Poison erupts");
            },
            damageLogId: DamageLogId, target: target, damageOverTime: true);
        _active[target] = poison;
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target) { }

    private sealed class Eruption : MaraAbility
    {
        public Eruption(Mara owner) : base(owner, LogIds.Effect(EruptionEffectId), EffectName)
        {
            BaseCoefficient = EruptionCoefficient;
            HasCreepingDeath = true;
        }

        public override void Execute(SimulationContext ctx, EnemyTarget target) { }
    }
}
