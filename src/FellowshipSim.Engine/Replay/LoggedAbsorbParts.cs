namespace FellowshipSim.Engine.Replay;

/// <summary>
/// A logged <c>absorbed</c> part on a player as a share of the hit (<see cref="SimulationContext.DealDamageTo"/>): an
/// absorb's part is its share, and the hit's health damage loses a share twice, so the part spares twice its amount. The
/// log's health rises by Σ part after the hit's own reading of health before − amount, so the hit took (amount + absorbed)
/// − 2 × Σ part (data/research/tank-healer/amount-fix, rise-by-effect.txt: rise = absorbed or full health in every hit of
/// 8 absorb effects). A part of an effect with no absorb (<see cref="NotAbsorbs"/>) spares its own amount once: a share of
/// half its amount.
/// </summary>
public static class LoggedAbsorbParts
{
    /// <summary>
    /// The logged effects whose <c>absorbed</c> part is no absorb, with their combat log IDs: Aeona's Aura of Deferred Fate
    /// (effect 2739, StaggerDamageAdditionFactor 0.3: the part comes back as damage over 15 s; no rise after 78 of 82 hits)
    /// and Xavian's Aura of Solace (effect 2666, the 10% of an ally's damage the aura moves to Xavian,
    /// <c>Sune.DamageTransferAura.DamageTransfer.DamageTransferFactor</c>; no rise after 7 of 10 hits).
    /// </summary>
    public static readonly IReadOnlySet<int> NotAbsorbs = new HashSet<int> { 1002739, 1002666 };

    /// <summary>The share of a hit a logged part <paramref name="amount"/> of effect <paramref name="abilityId"/> stands for.</summary>
    public static double Share(int abilityId, double amount) => NotAbsorbs.Contains(abilityId) ? amount / 2 : amount;
}
