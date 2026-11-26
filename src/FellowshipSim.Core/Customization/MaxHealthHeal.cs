namespace FellowshipSim.Core.Customization;

/// <summary>
/// The heals and absorbs of a share of the hero's own max health that no ability casts: the gem powers' and Gilded Broach's.
/// </summary>
public static class MaxHealthHeal
{
    /// <summary>
    /// Heals the hero's member for <paramref name="share"/> of its max health, with no crit and no spread
    /// (<see cref="SimulationContext.ApplyHeal"/>, a heal of no ability). The heal effects' calculation is
    /// <c>CRUserDefinedHealCalculation</c> with <c>Override</c> of the <c>MaxHealth</c> attribute. UNVERIFIED: no log has its
    /// crit, spread or Expertise term.
    /// </summary>
    public static HealingDone Instant(SimulationContext ctx, Hero hero, double share) =>
        ctx.ApplyHeal(hero, null, ctx.HeroMember, share * ctx.HeroMember.Health.Max, canCrit: false, 0.0, 1.0, 0.0);

    /// <summary>
    /// Gives the hero's member an absorb of <paramref name="share"/> of its max health, lasting <paramref name="durationSeconds"/>
    /// (<see cref="SimulationContext.ApplyAbsorb"/>). The amount is the share of max health times (1 + Expertise), the term the
    /// absorb amount function has for every absorb (native <c>CrAddOnAbsorbValue</c> 0x14521BE40, multiply at 0x14521C000; WP05's
    /// open item). UNVERIFIED: no log shows a max health share absorb's amount.
    /// </summary>
    public static Absorb? Absorb(SimulationContext ctx, Hero hero, int effectId, double share, double durationSeconds, double consumptionScaler) =>
        ctx.ApplyAbsorb(ctx.HeroMember, hero, effectId, share * ctx.HeroMember.Health.Max * (1.0 + hero.Expertise(ctx.CurrentTime)),
            durationSeconds, consumptionScaler);
}
