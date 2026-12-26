using FellowshipSim.Core.Overrides;

namespace FellowshipSim.Core.Heroes.Helena.Abilities;

public partial class SweepingStrikeBleed : HelenaAbility
{
    public const int EffectId = 1276;
    public const string EffectName = "Sweeping Strike Bleed";
    public const double Coefficient = 0.6;
    public const double PeriodSeconds = 1.5;
    public const double DurationSeconds = 12.0;

    public static readonly AuraDef Debuff = AuraDef.Tuned(t => AuraDef.Effect("Sweeping Strike", EffectId, t.Of<Tuning>().DurationSeconds));

    public sealed partial class Tuning : RecordTuning;

    public Tuning Tuned => field ??= Tunings.Of<Tuning>();

    private readonly AuraDef _debuff;

    private readonly Dictionary<EnemyTarget, PeriodicEffect> _active = new();
    private SimulationContext? _fight;

    public SweepingStrikeBleed(Helena owner) : base(owner, LogIds.Effect(EffectId), EffectName)
    {
        BaseCoefficient = Coefficient;
        DamageLogId = LogIds.Effect(EffectId);
        _debuff = Tunings.Aura(Debuff);
        owner.DotDamageIds.Add(DamageLogId);
    }

    private void SameFight(SimulationContext ctx)
    {
        if (_fight == ctx) return;
        _active.Clear();
        ctx.EnemyDemising += (c, enemy) =>
        {
            if (_active.Remove(enemy, out var bleed)) bleed.Stop(c);
        };
        _fight = ctx;
    }

    public bool IsOn(EnemyTarget? target, SimulationContext ctx)
    {
        SameFight(ctx);
        return target != null && _active.TryGetValue(target, out var bleed) && bleed.IsActive;
    }

    public void ApplyTo(SimulationContext ctx, EnemyTarget target)
    {
        SameFight(ctx);
        var now = ctx.CurrentTime;
        var duration = Tuned.DurationSeconds;
        if (_active.Remove(target, out var old))
        {
            if (old.IsActive) duration += Math.Max(0.0, (old.End - now).TotalSeconds);
            old.Stop(ctx);
        }
        target.Auras.Apply(_debuff.WithDuration(duration), now);
        PeriodicEffect? bleed = null;
        bleed = PeriodicEffect.BeginHasted(ctx, Owner, Name, duration, Tuned.PeriodSeconds, tickOnStart: false, partialFinalTick: true,
            onTick: (c, fraction) =>
            {
                if (!target.IsSleeping) DealDamage(c, target, damageMultiplier: fraction);
            },
            onEnd: (c, _) =>
            {
                if (_active.GetValueOrDefault(target) == bleed) _active.Remove(target);
            },
            damageLogId: DamageLogId, target: target, damageOverTime: true);
        _active[target] = bleed;
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target) { }

    protected override bool CanCast(SimulationContext ctx, bool explain, out CastRefusal refusal)
    {
        refusal = new(CastRefusalKind.Requirement, explain ? $"{Name} is applied by Sweeping Strike" : null);
        return false;
    }
}
