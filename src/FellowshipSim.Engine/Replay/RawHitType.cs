namespace FellowshipSim.Engine.Replay;

/// <summary>
/// A log damage event's <c>hitType</c>. The numbers are the log's: the game's own <c>EHitType</c> has other ordinals
/// (Miss 1, Parry 2, Dodge 7, Block 8), so the log re-encodes it. Counts of enemy-to-player damage in the 56 whole-fight files:
/// Hit 132,275; Critical 1,316; Miss 5,099; Block 18,997; Dodge 10,879; Parry 21,804.
/// </summary>
public enum RawHitType
{
    /// <summary>Amount 0 on enemy melee Attacks on a tank. Source: 5,099 hits, 1,582 of Helena's 32,092 melee Attacks (4.9%).</summary>
    Miss = 0,
    Hit = 1,
    Critical = 2,
    /// <summary>
    /// A hit with an amount, on Helena alone: 14,774 of her 32,092 melee Attacks (46%) and no hit on Meiko or Xavian.
    /// UNVERIFIED: that the game's Block is the type.
    /// </summary>
    Block = 4,
    /// <summary>
    /// Amount 0. Source: 20 Helena fights, 7 on 1,486 of 32,092 melee Attacks (4.6%) against 0.05 dodge; 16 Meiko fights, 7 on
    /// 6,463 of 24,161 (26.7%) against dodge 0.20 (base 0.05, Spirited Vortex +0.15; Meiko's parry is 0.10) with 8 on 8.7%.
    /// </summary>
    Dodge = 7,
    /// <summary>
    /// Amount 0. Source: 20 Helena fights, 8 on 1,513 of 32,092 melee Attacks (4.7%) against 0.05 parry; 16 Meiko fights, 8 on
    /// 2,109 of 24,161 (8.7%) against parry 0.10 (base 0.05, Spirited Strikes +0.05); 20 Xavian fights, 8 on 15,907 of 36,784
    /// (43%). UNVERIFIED: the name for 8, since the game's enumeration does not give the log's ordinals.
    /// </summary>
    Parry = 8,
}
