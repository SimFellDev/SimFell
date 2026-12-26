using FellowshipSim.Core.Overrides;

namespace FellowshipSim.Core.Heroes.Mara.Abilities;

public partial class SeethingPoison : MaraDot
{
    public const int EffectId = 1716;
    public const string EffectName = "Seething Poison";
    public const double Coefficient = 1.2276;
    public const double TickSeconds = 2.0;
    public const double PoisonSeconds = 60.0;
    public const double HemorrhageDamage = 1.2;
    public const int PredatorsRushEffectId = 1715;
    public const double PredatorsRushEnergyRegen = 1.2;

    public static readonly AuraDef PredatorsRush = AuraDef.Effect("Predator's Rush", PredatorsRushEffectId);

    public sealed partial class Tuning : RecordTuning;

    public Tuning Tuned => field ??= Tunings.Of<Tuning>();

    public SeethingPoison(Mara owner) : base(owner, EffectId, EffectName, Coefficient,
        owner.Tunings.Of<Tuning>().TickSeconds, owner.Tunings.Of<Tuning>().PoisonSeconds)
    {
        HasCreepingDeath = true;
        DamageOverTime = true;
        owner.EnergyRegenMultipliers.Add(now => owner.Auras.HasAura(PredatorsRush, now) ? Tuned.PredatorsRushEnergyRegen : 1.0);
        owner.Hemorrhage.TargetMultipliers.Add((enemy, ctx) => IsOn(enemy, ctx) ? Tuned.HemorrhageDamage : 1.0);
        Removed += (ctx, _) => Ended(ctx);
    }

    public void ApplyTo(SimulationContext ctx, EnemyTarget target)
    {
        foreach (var other in Targets(ctx).ToList()) Remove(ctx, other);
        Apply(ctx, target);
        Mara.Auras.Apply(PredatorsRush, ctx.CurrentTime);
    }

    private void Ended(SimulationContext ctx)
    {
        if (ActiveCount(ctx) == 0) Mara.Auras.Remove(PredatorsRush, ctx.CurrentTime);
    }
}
