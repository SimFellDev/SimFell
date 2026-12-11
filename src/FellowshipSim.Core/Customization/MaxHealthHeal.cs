namespace FellowshipSim.Core.Customization;

public static class MaxHealthHeal
{
    public static HealingDone Instant(SimulationContext ctx, Hero hero, double share, bool notReflectable = false) =>
        ctx.ApplyHeal(hero, null, ctx.HeroMember, share * ctx.HeroMember.Health.Max, canCrit: false, 0.0, 1.0, 0.0, notReflectable: notReflectable);

    public static Absorb? Absorb(SimulationContext ctx, Hero hero, int effectId, double share, double durationSeconds, double consumptionScaler,
        Ability? ability) =>
        ctx.ApplyAbsorb(ctx.HeroMember, hero, effectId, share * ctx.HeroMember.Health.Max, durationSeconds, consumptionScaler, ability);
}
