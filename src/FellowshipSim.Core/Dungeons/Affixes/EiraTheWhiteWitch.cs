using FellowshipSim.Core.Domain;

namespace FellowshipSim.Core.Dungeons.Affixes;

/// <summary>Dungeon affix 22: an optional miniboss and its boon. The run's enemies are unchanged.</summary>
public sealed partial class EiraTheWhiteWitch : DungeonAffix
{
    /// <summary>
    /// Effect 2491 "Winter Rune Shield" (<c>GE_DungeonModifier_WinterWitch_BoonAoeBuff_DamageReduction</c>), which effect 2492's
    /// <c>CRLinkedEffectComponent</c> applies to its target: its one modifier, IncomingDamageMultiplier MultiplyCompound, row
    /// <c>DM_WinterWitch.AoeBoon.Buff.IncomingDamageMultiplier</c>.
    /// </summary>
    public const int WinterRuneShieldEffectId = 2491;

    /// <summary>Effect 2491's IncomingDamageMultiplier: row <c>DM_WinterWitch.AoeBoon.Buff.IncomingDamageMultiplier</c>.</summary>
    public const double WinterRuneShieldIncomingDamageMultiplier = 0.5;

    /// <summary>
    /// The White Witch's Boon: Shield (effect 2492, a Winter Rune's absorb on a player who steps in) with the damage taken of
    /// its linked effect 2491. The logs have 2492 alone (1002492; 1002491 is in none of the 56 whole-fight files), so the aura
    /// carries the term. Logs: every enemy hit under 1002492 is twice the engine's damage after mitigation without the term
    /// (7Zmfx9gq6HjvThzc fight 1, Spiritual Surge at 563,818 ms: 59,744 against 29,872), and four times under 1002492 and
    /// Storm Shield (1002700) together (Vigour's fights, 34 hits). UNVERIFIED: whether 2491 ends with 2492 (its own policy
    /// is Infinite; the logs' ratio is 1.0 under the boon 1002493 alone).
    /// </summary>
    public static readonly AuraDef BoonShield = AuraDef.Effect("The White Witch's Boon: Shield", TheWhiteWitchsBoonShieldEffectId,
        TheWhiteWitchsBoonShieldDuration, modifiers: StatModifier.More(StatType.IncomingDamageMultiplier, WinterRuneShieldIncomingDamageMultiplier));

    public override int Id => AffixId;
    public override string Name => AffixName;

    internal override void Begin(AffixRun run) { }
}
