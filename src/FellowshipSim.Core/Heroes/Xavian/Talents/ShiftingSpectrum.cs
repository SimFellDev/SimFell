namespace FellowshipSim.Core.Heroes.Xavian.Talents;

/// <summary>
/// Talent 576: "While at 40% health or below, you take 20% reduced damage." Effect 2653: IncomingDamageMultiplier ×
/// <see cref="Constants.IncomingDamageMultiplier"/>, MultiplyCompound, while Health / MaxHealth ≤
/// <see cref="Constants.HealthThreshold"/> (<c>GA_Sune_Talent_LowHealthDamageReduction_HealthMonitor</c> offset 612:
/// <c>WaitForAttributeChangeRatioThreshold</c>, comparison 4 LessThanOrEqualTo; applied at 105 to 368, removed at 396 to 522).
/// A situational aura: a replay follows the log's events of it, and a sim applies and removes it at each health change.
/// </summary>
public partial class ShiftingSpectrum : Talent
{
    public static readonly AuraDef Buff = AuraDef.Effect(TalentName, 2653,
        modifiers: StatModifier.More(StatType.IncomingDamageMultiplier, Constants.IncomingDamageMultiplier));

    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        hero.SituationalAuras.Add(Buff);
        void Follow(SimulationContext ctx)
        {
            if (hero.FollowsLog) return;
            var now = ctx.CurrentTime;
            bool low = ctx.HeroMember.Health is { IsDead: false, Max: > 0 } health && health.Current / health.Max <= Constants.HealthThreshold;
            if (low == hero.Auras.HasAura(Buff, now)) return;
            if (low) hero.Auras.Apply(Buff, now);
            else hero.Auras.Remove(Buff, now);
        }
        hero.FightBegun += Follow;
        hero.OnHealthChanged += (_, ctx) => Follow(ctx);
    }
}
