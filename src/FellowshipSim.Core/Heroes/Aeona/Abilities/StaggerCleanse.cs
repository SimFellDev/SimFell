namespace FellowshipSim.Core.Heroes.Aeona.Abilities;

/// <summary>
/// The cleanse of Amend Fate and Restore Continuity: up to coefficient × Intellect × (1 + Expertise) × a spread from
/// <see cref="SpreadMin"/> to <see cref="SpreadMax"/> of a member's Stagger, and a heal of the amount cleansed times the heal
/// multiplier under the ability's ID: preset <c>AeonaStaggerHeal</c>, which crits and takes the member's incoming heal
/// multipliers and no HealScale, BalancingHealAura, Expertise or spread (game data, <c>DT_EffectCalculationPresets</c>). The
/// Mana gained is <see cref="ManaFactor"/> of max Mana times the share of the member's max health cleansed. UNVERIFIED: the
/// cleanse amount's terms and the Mana formula (rows <c>StaggerRemovalIntCoefficient</c>, <c>StaggerRemovalSpreadMin</c>,
/// <c>StaggerRemovalSpreadMax</c>, <c>StaggerRemovalPercentageToManaGained.ManaFactor</c> of abilities 1964 and 1973; their
/// graphs are not read).
/// </summary>
public static class StaggerCleanse
{
    /// <summary>Game data: row <c>StaggerRemovalSpreadMin</c> of abilities 1964 and 1973.</summary>
    public const double SpreadMin = 0.9;
    /// <summary>Game data: row <c>StaggerRemovalSpreadMax</c> of abilities 1964 and 1973.</summary>
    public const double SpreadMax = 1.1;
    /// <summary>Game data: row <c>StaggerRemovalPercentageToManaGained.ManaFactor</c> of abilities 1964 and 1973.</summary>
    public const double ManaFactor = 0.32;

    /// <summary>Cleanses and heals <paramref name="member"/>; returns the amount cleansed.</summary>
    public static double Cleanse(SimulationContext ctx, Aeona aeona, AeonaAbility ability, PartyMember member, double coefficient,
        double healMultiplier)
    {
        if (member.Health.IsDead) return 0.0;
        var now = ctx.CurrentTime;
        double spread = SpreadMin + (SpreadMax - SpreadMin) * ctx.PartyRng.NextDouble();
        double most = coefficient * aeona.PrimaryAttribute(now) * (1.0 + aeona.Expertise(now)) * spread;
        double cleansed = aeona.DeferredFate.Cleanse(member, most);
        if (cleansed <= 0) return 0.0;
        ctx.ApplyHeal(aeona, ability, member, cleansed * healMultiplier, canCrit: true, aeona.CritChance(now), aeona.CritMultiplier(now), 0.0);
        aeona.GainMana(ctx, ManaFactor * Aeona.Mana.Max * cleansed / member.Health.Max);
        aeona.RaiseStaggerCleansed(ctx, ability, member, cleansed);
        return cleansed;
    }
}
