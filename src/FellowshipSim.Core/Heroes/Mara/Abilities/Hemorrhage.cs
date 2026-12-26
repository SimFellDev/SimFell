using FellowshipSim.Core.Overrides;

namespace FellowshipSim.Core.Heroes.Mara.Abilities;

public partial class Hemorrhage : MaraDot
{
    public const int EffectId = 1724;
    public const string EffectName = "Hemorrhage";
    public const double Coefficient = 0.9841;
    public const double TickSeconds = 3.0;
    public const double EnergyPerTick = 2.0;
    public const double RefreshCarryover = 0.3;

    public sealed partial class Tuning : RecordTuning;

    public Tuning Tuned => field ??= Tunings.Of<Tuning>();

    public Hemorrhage(Mara owner) : base(owner, EffectId, EffectName, Coefficient,
        owner.Tunings.Of<Tuning>().TickSeconds, owner.Tunings.Of<HemorrhagingStrike.Tuning>().BaseDuration)
    {
        HasCreepingDeath = true;
        RefreshCarryoverFraction = Tunings.Of<Tuning>().RefreshCarryover;
        DamageOverTime = true;
    }

    public List<double> ApplicationPeriodMultipliers { get; } = new();

    public List<double> AbilityPeriodMultipliers { get; } = new();

    public Func<SimulationContext, EnemyTarget, IEnumerable<EnemyTarget>?>? ReapplicationTargets { get; set; }

    public void ApplyFromStrike(SimulationContext ctx, EnemyTarget target, double durationSeconds)
    {
        if (ReapplicationTargets?.Invoke(ctx, target)?.ToList() is { } others)
        {
            Reapply(ctx, Apply(ctx, target, durationSeconds), others);
            return;
        }
        Apply(ctx, target, durationSeconds, ApplicationPeriodScaler());
    }

    private double ApplicationPeriodScaler()
    {
        var scaler = ListenerPeriodScaler();
        foreach (var periodMultiplier in AbilityPeriodMultipliers) scaler *= periodMultiplier;
        return scaler;
    }

    private double ListenerPeriodScaler()
    {
        var scaler = 1.0;
        foreach (var periodMultiplier in ApplicationPeriodMultipliers) scaler *= periodMultiplier;
        return scaler;
    }

    private void Reapply(SimulationContext ctx, Instance source, IReadOnlyList<EnemyTarget> others)
    {
        var struck = source.Target;
        var duration = Math.Max(0.0, (source.End - ctx.CurrentTime).TotalSeconds);
        var scaler = ListenerPeriodScaler() * ApplicationPeriodScaler();
        Remove(ctx, struck);
        foreach (var enemy in others.Where(e => e != struck).Append(struck))
        {
            Remove(ctx, enemy);
            Apply(ctx, enemy, duration, scaler);
        }
    }

    protected override void DealTick(SimulationContext ctx, Instance dot, double fraction)
    {
        Mara.GainEnergyWithMaiden(Tuned.EnergyPerTick, ctx);
        base.DealTick(ctx, dot, fraction);
    }

    public double TickDamage(SimulationContext ctx, EnemyTarget target) => BaseDamage(ctx, target);

    public double TicksIn(double durationSeconds, SimTime now) =>
        durationSeconds * (1.0 + Owner.GetHaste(now)) / (PeriodSeconds * ApplicationPeriodScaler());
}
