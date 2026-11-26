namespace FellowshipSim.Engine.Replay;

/// <summary>
/// The damage a logged <c>absorbed</c> part on a player prevents. A part of an absorb is its deduction, and the absorb
/// prevents the part ÷ its consumption scaler: the log's health rises by Σ part after the hit's own reading of health
/// before − amount, so the hit took (amount + absorbed) − 2 × Σ part (data/research/tank-healer/amount-fix,
/// rise-by-effect.txt). A part of an effect with no absorb (<see cref="NotAbsorbs"/>) prevents its own amount.
/// </summary>
public static class LoggedAbsorbParts
{
    /// <summary>
    /// The consumption scaler of a logged absorb: <c>AbsorbConsumptionScaler</c> 0.5 on every absorb effect record of the
    /// logged absorbs (Meticulous Runesmith 2289, Luminous Barrier 1321, The Dragon's Embrace 2854, Unyielding Bloom 2172,
    /// Natural Protector 2240, Oblivion's Embrace 2736, Sentinel's Bastion - II 1969, The White Witch's Boon: Shield 2492),
    /// and Solar Shield's 0.5 set by caller (<c>Sune.SingleTargetAbsorb.IncomingDamageMultiplier</c>). Empowered Shield
    /// Slam: Barrier (2229) has it set by caller; UNVERIFIED: its rise after a hit is the absorbed amount in 62% of 78 hits
    /// and full health in the rest, as a 0.5 absorb's.
    /// </summary>
    public const double ConsumptionScaler = 0.5;

    /// <summary>
    /// The logged effects whose <c>absorbed</c> part is no absorb, with their combat log IDs: Aeona's Aura of Deferred Fate
    /// (effect 2739, StaggerDamageAdditionFactor 0.3: the part comes back as damage over 15 s; no rise after 78 of 82 hits)
    /// and Xavian's Aura of Solace (effect 2666, the 10% of an ally's damage the aura moves to Xavian,
    /// <c>Sune.DamageTransferAura.DamageTransfer.DamageTransferFactor</c>; no rise after 7 of 10 hits).
    /// </summary>
    public static readonly IReadOnlySet<int> NotAbsorbs = new HashSet<int> { 1002739, 1002666 };

    /// <summary>The damage a logged part <paramref name="amount"/> of effect <paramref name="abilityId"/> prevents.</summary>
    public static double Prevented(int abilityId, double amount) => NotAbsorbs.Contains(abilityId) ? amount : amount / ConsumptionScaler;
}
