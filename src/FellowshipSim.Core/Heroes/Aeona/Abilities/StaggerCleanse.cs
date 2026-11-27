namespace FellowshipSim.Core.Heroes.Aeona.Abilities;

/// <summary>
/// The cleanse of Amend Fate and Restore Continuity: up to coefficient × Intellect × (1 + Expertise) × a spread from the
/// ability's <c>StaggerRemovalSpreadMin</c> to its <c>StaggerRemovalSpreadMax</c> of a member's Stagger. The amount cleansed
/// is healed times the heal multiplier under the ability's ID: preset <c>AeonaStaggerHeal</c> crits, takes the member's
/// incoming heal multipliers and has no HealScale, BalancingHealAura, Expertise or spread (game data,
/// <c>DT_EffectCalculationPresets</c>). The Mana gained is the ability's
/// <c>StaggerRemovalPercentageToManaGained.ManaFactor</c> of max Mana times the share of the member's max health cleansed.
/// UNVERIFIED: the cleanse amount's terms and the Mana formula (rows <c>StaggerRemovalIntCoefficient</c>,
/// <c>StaggerRemovalSpreadMin</c>, <c>StaggerRemovalSpreadMax</c>, <c>StaggerRemovalPercentageToManaGained.ManaFactor</c> of
/// abilities 1964 and 1973; their graphs are not read).
/// </summary>
public static class StaggerCleanse
{
    /// <summary>
    /// Cleanses and heals <paramref name="member"/> with the ability's rows (<paramref name="coefficient"/>,
    /// <paramref name="spreadMin"/>, <paramref name="spreadMax"/>, <paramref name="manaFactor"/>,
    /// <paramref name="healMultiplier"/>); returns the amount cleansed.
    /// </summary>
    public static double Cleanse(SimulationContext ctx, Aeona aeona, AeonaAbility ability, PartyMember member, double coefficient,
        double spreadMin, double spreadMax, double manaFactor, double healMultiplier)
    {
        if (member.Health.IsDead) return 0.0;
        var now = ctx.CurrentTime;
        double spread = spreadMin + (spreadMax - spreadMin) * ctx.PartyRng.NextDouble();
        double most = coefficient * aeona.PrimaryAttribute(now) * (1.0 + aeona.Expertise(now)) * spread;
        double cleansed = aeona.DeferredFate.Cleanse(member, most);
        if (cleansed <= 0) return 0.0;
        ctx.ApplyHeal(aeona, ability, member, cleansed * healMultiplier, canCrit: true, aeona.CritChance(now), aeona.CritMultiplier(now), 0.0);
        aeona.GainMana(ctx, manaFactor * Aeona.Mana.Max * cleansed / member.Health.Max);
        aeona.RaiseStaggerCleansed(ctx, ability, member, cleansed);
        return cleansed;
    }
}
