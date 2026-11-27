using FellowshipSim.Core.Customization.Sigils;
using FellowshipSim.Core.Dungeons.Affixes;

namespace FellowshipSim.Engine.Replay;

/// <summary>
/// Buffs other players put on the replayed player that change the player's damage, and auras on enemies that change the
/// damage the enemy takes. In a replay, a logged aura from another actor is applied with the effect listed here (one
/// instance per giver; the log decides when it ends). Logged buffs on the player not listed here are reported as
/// unmodeled in the review: add them here when they matter.
/// </summary>
public static class PartyBuffs
{
    /// <summary>
    /// A buff from another player. When it comes from one of the giver's sigils, <see cref="ValueByGiverRank"/> holds its
    /// modifier value at each sigil rank, and the giver's rank (gear ranks + weapon-tree points) picks the value. A buff the
    /// log never shows, linked to an effect it does, has <see cref="LoggedAs"/>: the log ID of the effect whose presence it
    /// follows, and with <see cref="GiverTalentId"/> only a giver with that talent has it.
    /// </summary>
    public sealed record PartyBuff(AuraDef Aura, IReadOnlyList<double>? ValueByGiverRank = null, string? SigilName = null, int SigilId = 0,
        int? LoggedAs = null, int? GiverTalentId = null)
    {
        /// <summary>The log ID whose events give and take the buff.</summary>
        public int LogId => LoggedAs ?? Aura.LogId;
    }

    public const int ImbuedBloodEffectId = 55;
    public const int ShadowsDefeatEffectId = 2221;
    public const int AnomalousInstabilityEffectId = AnomalousOrbs.AnomalousInstabilityEffectId;
    public const int GreedsEmbraceEffectId = 649;
    public const int BloodFrenzyEffectId = 192;
    public const int BloodScentEffectId = 3045;
    public const int GreedyEffectId = 194;
    public const int OrbEnergyEffectId = 2437;
    public const int RainOfBloodEffectId = 2896;
    public const int ReturnedBuffEffectId = 2463;
    public const int WardstoneVulnerableEffectId = 1112;
    public const int WardstoneFocusingVulnerableEffectId = 1108;
    public const int StormsFuryEffectId = StormShield.StormsFuryEffectId;
    public const int PiercingStrikeEffectId = 2209;
    public const int CrushArmorEffectId = 730;
    public const int FerociousBiteBleedEffectId = 2881;
    public const int FerociousBiteDebuffEffectId = 2882;
    public const int NaturalSelectionEffectId = 2731;

    /// <summary>Natural Selection's Stamina multiplier (export effect 2731: Stamina Multiplicitive 1.25).</summary>
    public const double NaturalSelectionStamina = 1.25;

    /// <summary>
    /// The aura of a creature's debuff on the player: the modifiers of effect <paramref name="effectId"/> among the effects
    /// <paramref name="abilities"/> apply (<see cref="EnemyActions.AuraOf"/>, the aura a sim puts on the member it hits).
    /// </summary>
    public static AuraDef EnemyDebuff(IReadOnlyList<CreatureAbilitySlot> abilities, int effectId) =>
        EnemyActions.AuraOf(abilities.SelectMany(s => s.Applies).First(e => e.Id == effectId))
        ?? throw new InvalidOperationException($"Effect {effectId} has no modifier of an attribute.");

    public static readonly PartyBuff[] All =
    [
        // Inspired Allegiance (sigil 2): Haste rating for the giver and allies, by the giver's rank.
        new(AuraDef.Effect(InspiredAllegiance.SigilName, InspiredAllegiance.BuffEffectId,
                modifiers: StatModifier.Add(StatType.HasteRating, InspiredAllegiance.Constants.BuffAdditionalHasteRatingByRank[0])),
            InspiredAllegiance.Constants.BuffAdditionalHasteRatingByRank, InspiredAllegiance.SigilName, InspiredAllegiance.SigilId),

        // Imbued Blood: Expertise per stack.
        new(AuraDef.Effect("Imbued Blood", ImbuedBloodEffectId, maxStacks: 15, modifiers: StatModifier.Add(StatType.Expertise, 0.01))),

        // Shadow's Defeat: more damage and increased Haste.
        new(AuraDef.Effect("Shadow's Defeat", ShadowsDefeatEffectId, 60,
            modifiers: [StatModifier.More(StatType.DamageScale, 1.2), StatModifier.Increased(StatType.Haste, 1.2)])),

        // Greedy (Greedspawned affix): effect modifier DamageScale, Multiplicitive per stack.
        new(AuraDef.Effect("Greedy", GreedyEffectId, maxStacks: 10, modifiers: StatModifier.Increased(StatType.DamageScale, 1.02))),

        // Storm's Fury (Storm Shield affix 25, Storm Shield: Lightning Strike, ability 1946): Critical Strike chance
        // (effect modifier CritChance, Additive). Logs: the Environment gives it to every player of a Storm Shield
        // run (16 downloaded fights).
        new(StormShield.StormsFury),

        // Storm Shield (Storm Shield affix 25, ability 1946): damage taken × 0.5 for the 8 s countdown (StormShield.Shield).
        // Logs: the Environment gives 1002700 to every player of a Storm Shield run.
        new(StormShield.Shield),

        // The White Witch's Boon: Shield (Eira the White Witch affix 22, effect 2492): damage taken × 0.5 of its linked effect
        // 2491 (EiraTheWhiteWitch.BoonShield). Logs: a Winter Rune gives 1002492 to the player who steps in.
        new(EiraTheWhiteWitch.BoonShield),

        // Runic Aegis (Xurath, Fist of the Warden, effect 3033): no modifier of its own; the replay multiplies Unholy Hymn's
        // hits by its factor while the log's aura is up (HealthReplay, RunicAegis.FactorOn).
        new(Core.Dungeons.RunicAegis.Aura),

        // Shadow Lord's Weakness (Emissary of the Shadow Lord, effect 2219): no modifier of its own; the replay multiplies the
        // Shadow Lord's Aura's pulses by its factor at the log's stacks (HealthReplay, ShadowLordsWeakness.FactorOn).
        new(Core.Dungeons.ShadowLordsWeakness.Aura),

        // Orb Energy: additional damage per stack (effect modifier DamageScale, Multiplicitive).
        new(AuraDef.Effect("Orb Energy", OrbEnergyEffectId, maxStacks: 99, modifiers: StatModifier.Increased(StatType.DamageScale, 1.05))),

        // Rain of Blood (Overlord Varux): damage dealt per stack (effect modifier DamageScale, Multiplicitive).
        new(AuraDef.Effect("Rain of Blood", RainOfBloodEffectId, maxStacks: 100, modifiers: StatModifier.Increased(StatType.DamageScale, 1.05))),

        // Returned Buff (Deathless Katrine's Sever Soul, ability 589): effect 2463 modifier DamageScale MultiplyCompound.
        // Logs: Rime's hits under it exceed the engine's without it (NhBnFXmy3bJg9Cav fight 33).
        new(AuraDef.Effect("Returned Buff", ReturnedBuffEffectId, modifiers: StatModifier.More(StatType.DamageScale, 1.4))),

        // Piercing Strike (Cruel Warden, ability 915): effect 2209, Armor Multiplicitive 0.8 for 6 s, on the player it hits
        // (the creature's generated record). Logs: the tanks' hits under 1002209 read 0.89 to 0.94 of the engine's without
        // it (Helena, Meiko and Xavian, data/research/tank-healer/tank-armor-terms/*-gleaming2.txt and *-oak.txt).
        new(EnemyDebuff(CruelWardenGameCreature.Abilities, PiercingStrikeEffectId)),

        // Crush Armor (Barbarous Lasher, ability 609): effect 730, Armor Multiplicitive 0.9 a stack, 99 stacks, 12 s (the
        // creature's generated record; the codex's 99-stack value −8.9 is 1 + 99 × (0.9 − 1)). Logs: the tanks' hits under
        // 1000730 read 0.941 and 0.946 of the engine's without it and 1.000 with it (Helena 8vb2pTAhFQRcktaD fight 2, Xavian
        // CwmX2Tb8GA6hyc1v fight 8), and 0.965 and 1.018 in Xavian's 3ZFzwxmn4JaYqR12 fight 1. Helena's pWmcV42K39GHTLQX
        // fight 23 (no Oak, 299 hits) reads 1.000 without it and 1.053 with it: not explained.
        new(EnemyDebuff(BarbarousLasherGameCreature.Abilities, CrushArmorEffectId)),

        // Ferocious Bite (Dire Wolf, ability 2090): effect 2882 GE_SP_FrostWolf_Bite_Debuff, PhysicalIncomingDamageMultiplier
        // Multiplicitive 1.05 a stack, 3 stacks, 6 s (the creature's generated record, row
        // SP_FrostWolf.Bite.Debuff.IncomingPhysicalDamageMultiplier). The log has no 1002882: each Bite applies one stack of the
        // bleed 2881 and one of 2882 (GA_SP_FrostWolf_Bite ubergraph 156 and 231), both AggregateByTarget with the row
        // SP_FrostWolf.Bite.Debuff.StackCountMax, so the debuff follows the logged 1002881's stacks. Logs: the tanks' hits
        // under 1002881 read 0.91 to 0.94 of the engine's without it (Helena Prvc4XmbdHBaVRKy fight 12, xkGbdm8aNDwTcgjF
        // fight 17; Meiko Hzc78X3TFPvMVnhb fight 3, PFtrX9RZJxmv1QfT fight 2).
        new(EnemyDebuff(DireWolfGameCreature.Abilities, FerociousBiteDebuffEffectId) with { LogId = LogIds.Effect(FerociousBiteBleedEffectId) }),

        // Enemy auras: only their damage taken is listed.
        // Anomalous Instability (Anomalous Orb affix): increased damage taken. Logs: hits on targets with it exceed
        // the engine's (Fc8v6yWxD14GQMnV fight 19, pWmcV42K39GHTLQX fight 23).
        new(AnomalousOrbs.Instability),

        // Vulnerable (Godfall Wardstone, stunned or interrupted through Brittle, ability 898; and Focusing, ability 896):
        // effect modifier IncomingDamageMultiplier, Multiplicitive. Logs: Rime's hits on Godfall Wardstones exceed
        // the engine's without it (GWChJ8P7tn6fHgV3 fight 20, AY1m6jPKTZyx4vz2 fight 9).
        new(AuraDef.Effect("Vulnerable", WardstoneVulnerableEffectId,
            modifiers: StatModifier.Increased(StatType.IncomingDamageMultiplier, 4.0))),
        new(AuraDef.Effect("Vulnerable", WardstoneFocusingVulnerableEffectId,
            modifiers: StatModifier.Increased(StatType.IncomingDamageMultiplier, 4.0))),

        // Greed's Embrace (Greedspawned Demon): reduced damage taken. Logs: hits fall below the engine's, and the log's
        // mitigated part of a hit is this 0.8 (pWmcV42K39GHTLQX fight 23 @ 41061874: amount 1,022, mitigated 4,087). The
        // replay script drops it from the comparison.
        new(AuraDef.Effect("Greed's Embrace", GreedsEmbraceEffectId,
            modifiers: StatModifier.More(StatType.IncomingDamageMultiplier, 0.2))),

        // Blood Frenzy (Raging Pillager): effect modifier IncomingDamageMultiplier, increased per stack. UNVERIFIED.
        new(AuraDef.Effect("Blood Frenzy", BloodFrenzyEffectId, maxStacks: 100,
            modifiers: StatModifier.Increased(StatType.IncomingDamageMultiplier, 1.03))),

        // Blood Scent (Stalking Grim): effect modifier IncomingDamageMultiplier, increased per stack. Logs: hits exceed the
        // engine's more with more stacks (dBgbn8wD1RxL7Kma fight 9).
        new(AuraDef.Effect("Blood Scent", BloodScentEffectId, maxStacks: 100,
            modifiers: StatModifier.Increased(StatType.IncomingDamageMultiplier, 1.1))),

        // Sylvie's auras on another player that change its damage taken: Ironleaf Ward (effect 1484, IncomingDamageMultiplier
        // MultiplyCompound 0.8), Dryad's Haven's reduction (effect 2468, PhysicalDamageReduction and MagicDamageReduction
        // Additive 0.1) and Bluey's Gambit on the protected ally (effect 1422, IncomingDamageMultiplier MultiplyCompound 0.95).
        // Effect 1422 has EffectLogic.System and no log event; Fluttercall: Protect (effect 1485) applies it to its target when
        // its Sylvie has the talent (export effect 1422 linkedBy 1485, talent 26), so it follows the log's 1001485 from a Sylvie
        // with talent 26 (BlueysGambitLogTests).
        new(Core.Heroes.Sylvie.Abilities.IronleafWard.Buff),
        new(Core.Customization.Legendaries.DryadsHaven.Reduction),
        new(Core.Heroes.Sylvie.Talents.BlueysGambit.OnAlly, LoggedAs: LogIds.Effect(Core.Heroes.Sylvie.Abilities.FluttercallProtect.ProtectEffectId),
            GiverTalentId: Core.Heroes.Sylvie.Talents.BlueysGambit.TalentId),

        // Sylvie's Natural Selection on each member (effect 2731 of ability 1956): Stamina Multiplicitive 1.25, with
        // EffectLogic.RemoveOnSourceDeath (export effect 2731). The log removes it from every member at the Sylvie's death and
        // applies it again at her return; the member's maxHitPoints is 0.81 of its value meanwhile (NaturalSelectionLogTests).
        new(AuraDef.Effect("Natural Selection", NaturalSelectionEffectId, modifiers: StatModifier.Increased(StatType.Stamina, NaturalSelectionStamina))),
        // Vigour's auras on another member that change its damage taken, each IncomingDamageMultiplier MultiplyCompound:
        // Lightshaper's Ward (effect 1342, 0.8, ability 111's ReducedIncomingDamageScale), Ceremony of Light (effect 2278, 0.9,
        // talent 393's DamageReduction.ReductionMultiplier) and Residual Luminosity (effect 2838, 0.95, ability 996's tooltip).
        // Meticulous Runesmith's shield (1002289) needs no entry: the log has its part of each hit as an absorbed event.
        new(Core.Heroes.Vigour.Abilities.LightshapersWard.Buff),
        new(Core.Heroes.Vigour.Talents.CeremonyOfLight.Buff),
        new(Core.Heroes.Vigour.Abilities.LuminousBarrier.Residual),

        // Aeona's auras on another member that change its damage taken. Resonant Fate's reduction (effect 3259):
        // IncomingDamageMultiplier MultiplyCompound 0.88 for 15 s (talent 536's tuning value OverhealToDamageReduction.IncomingDamageMultiplier). Aura of
        // Deferred Fate's staggered share (1002739) needs no entry: the log has its part of each hit as an absorbed event, and
        // the replay takes it with the other casters' absorbs.
        new(Core.Heroes.Aeona.Talents.ResonantFate.Reduction),

        // Helena's auras on another member that change its damage taken: Martial Command's share of her Toughness reduction
        // (effect 1240, physical and magic × 0.825 at Toughness level 4) and Grand Melee's friendly aura (effect 2205, magic
        // × 0.8, tuning FriendlyAura.IncomingMagicDamageScaler; allies within 15 m). Logs: magic hits on another player under
        // 1002205 have a median engine over log ratio of 1.25 alone (Vigour, 28 hits) and 1.43 to 1.52 with Martial Command.
        new(Core.Heroes.Helena.Talents.MartialCommand.PartyBuff),
        new(Core.Heroes.Helena.Abilities.GrandMelee.FriendlyAura),
    ];

    public static PartyBuff? Find(int logId) => All.FirstOrDefault(b => b.LogId == logId);
}
