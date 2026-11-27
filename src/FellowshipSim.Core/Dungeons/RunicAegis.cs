using FellowshipSim.Core.Domain;

namespace FellowshipSim.Core.Dungeons;

/// <summary>
/// Runic Aegis (effect 3033, <c>GE_MC_BossGuardian_Runes_RuneEffect</c>): Xurath, Fist of the Warden's Unholy Hymn
/// (ability 2177, <c>GA_MC_BossGuardian_Runes</c>) puts it on each player who stands on a rune during the 8 s cast. Its one
/// modifier is IncomingDamageMultiplier MultiplyCompound <see cref="HymnDamageTakenFactor"/> with the source tag requirement
/// <c>CustomAssetTags.MC.BossGuardian.Runes.Damage</c>, an asset tag of the Hymn's hit (effect 3034) alone: the aura reduces
/// the Hymn's explosion and no other hit. A replay follows the log's aura (<c>PartyBuffs</c>) and multiplies the Hymn's hits
/// by the factor while it is up.
/// </summary>
public static class RunicAegis
{
    public const int EffectId = 3033;

    /// <summary>The log ID of Unholy Hymn's hits: ability 2177 (the hit is effect 3034).</summary>
    public const int HymnAbilityId = 2177;

    /// <summary>
    /// Row <c>MC_BossGuardian.Runes.RuneDamageMultiplier</c> ("When players stand on rune."; effect 3033's modifier in the
    /// generated <c>XurathFistOfTheWardenGameCreature</c>). Logs: Unholy Hymn hits on players under 1003033 have a damage
    /// after mitigation 0.01 of the engine's without the term (1cAfr4DvZKzMqV76 fight 10, P1yMmDGAWhnHNXTQ fight 16,
    /// YFXWfABdbaMRPV6Q fight 6: 12 hits on Vigour and Elarion, ratios 100.0 to 107.8).
    /// </summary>
    public const double HymnDamageTakenFactor = 0.01;

    /// <summary>The aura on a player, with no modifier: its term is on the Hymn's hit alone (<see cref="FactorOn"/>).</summary>
    public static readonly AuraDef Aura = AuraDef.Effect("Runic Aegis", EffectId);

    /// <summary>The factor on a hit of log ID <paramref name="abilityId"/> on a player under the aura.</summary>
    public static double FactorOn(int abilityId) => abilityId == HymnAbilityId ? HymnDamageTakenFactor : 1.0;
}
