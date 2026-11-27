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
    /// (<see cref="SimulationContext.ApplyAbsorb"/>), with <paramref name="ability"/> as its source (<see cref="Core.Domain.Absorb.Ability"/>).
    /// The amount is the share of max health with no Expertise term. Combat logs: Sentinel's Bastion - II's <c>absorb</c> at its
    /// <c>applybuff</c> is 0.1500 of the player's <c>maxHitPoints</c> in Prvc4XmbdHBaVRKy fight 12 (Helena, 6,565 of 43,772) and
    /// xkGbdm8aNDwTcgjF fight 2 (Helena), players with Expertise from their gear.
    /// </summary>
    public static Absorb? Absorb(SimulationContext ctx, Hero hero, int effectId, double share, double durationSeconds, double consumptionScaler,
        Ability? ability) =>
        ctx.ApplyAbsorb(ctx.HeroMember, hero, effectId, share * ctx.HeroMember.Health.Max, durationSeconds, consumptionScaler, ability);
}
