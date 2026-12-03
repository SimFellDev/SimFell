using FellowshipSim.Core.Customization.Sigils;
using FellowshipSim.Core.Dungeons.Affixes;

namespace FellowshipSim.Engine.Replay;

public static class PartyBuffs
{
    public sealed record PartyBuff(AuraDef Aura, IReadOnlyList<double>? ValueByGiverRank = null, string? SigilName = null, int SigilId = 0,
        int? LoggedAs = null, int? GiverTalentId = null)
    {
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

    public const double NaturalSelectionStamina = 1.25;

    public static AuraDef EnemyDebuff(IReadOnlyList<CreatureAbilitySlot> abilities, int effectId) =>
        CreatureEffectAuras.AuraOf(abilities.SelectMany(s => s.Applies).First(e => e.Id == effectId))
        ?? throw new InvalidOperationException($"Effect {effectId} has no modifier of an attribute.");

    public static readonly PartyBuff[] All =
    [
        new(AuraDef.Effect(InspiredAllegiance.SigilName, InspiredAllegiance.BuffEffectId,
                modifiers: StatModifier.Add(StatType.HasteRating, InspiredAllegiance.Constants.BuffAdditionalHasteRatingByRank[0])),
            InspiredAllegiance.Constants.BuffAdditionalHasteRatingByRank, InspiredAllegiance.SigilName, InspiredAllegiance.SigilId),

        new(AuraDef.Effect("Imbued Blood", ImbuedBloodEffectId, maxStacks: 15, modifiers: StatModifier.Add(StatType.Expertise, 0.01))),

        new(AuraDef.Effect("Shadow's Defeat", ShadowsDefeatEffectId, 60,
            modifiers: [StatModifier.More(StatType.DamageScale, 1.2), StatModifier.Increased(StatType.Haste, 1.2)])),

        new(AuraDef.Effect("Greedy", GreedyEffectId, maxStacks: 10, modifiers: StatModifier.Increased(StatType.DamageScale, 1.02))),

        new(StormShield.StormsFury),

        new(StormShield.Shield),

        new(EiraTheWhiteWitch.BoonShield),

        new(Core.Dungeons.RunicAegis.Aura),

        new(Core.Dungeons.ShadowLordsWeakness.Aura),

        new(AuraDef.Effect("Orb Energy", OrbEnergyEffectId, maxStacks: 99, modifiers: StatModifier.Increased(StatType.DamageScale, 1.05))),

        new(AuraDef.Effect("Rain of Blood", RainOfBloodEffectId, maxStacks: 100, modifiers: StatModifier.Increased(StatType.DamageScale, 1.05))),

        new(AuraDef.Effect("Returned Buff", ReturnedBuffEffectId, modifiers: StatModifier.More(StatType.DamageScale, 1.4))),

        new(EnemyDebuff(CruelWardenGameCreature.Abilities, PiercingStrikeEffectId)),

        new(EnemyDebuff(BarbarousLasherGameCreature.Abilities, CrushArmorEffectId)),

        new(EnemyDebuff(DireWolfGameCreature.Abilities, FerociousBiteDebuffEffectId) with { LogId = LogIds.Effect(FerociousBiteBleedEffectId) }),

        new(AnomalousOrbs.Instability),

        new(AuraDef.Effect("Vulnerable", WardstoneVulnerableEffectId,
            modifiers: StatModifier.Increased(StatType.IncomingDamageMultiplier, 4.0))),
        new(AuraDef.Effect("Vulnerable", WardstoneFocusingVulnerableEffectId,
            modifiers: StatModifier.Increased(StatType.IncomingDamageMultiplier, 4.0))),

        new(AuraDef.Effect("Greed's Embrace", GreedsEmbraceEffectId,
            modifiers: StatModifier.More(StatType.IncomingDamageMultiplier, 0.2))),

        new(AuraDef.Effect("Blood Frenzy", BloodFrenzyEffectId, maxStacks: 100,
            modifiers: StatModifier.Increased(StatType.IncomingDamageMultiplier, 1.03))),

        new(AuraDef.Effect("Blood Scent", BloodScentEffectId, maxStacks: 100,
            modifiers: StatModifier.Increased(StatType.IncomingDamageMultiplier, 1.1))),

        new(Core.Heroes.Sylvie.Abilities.IronleafWard.Buff),
        new(Core.Customization.Legendaries.DryadsHaven.Reduction),
        new(Core.Heroes.Sylvie.Talents.BlueysGambit.OnAlly, LoggedAs: LogIds.Effect(Core.Heroes.Sylvie.Abilities.FluttercallProtect.ProtectEffectId),
            GiverTalentId: Core.Heroes.Sylvie.Talents.BlueysGambit.TalentId),

        new(AuraDef.Effect("Natural Selection", NaturalSelectionEffectId, modifiers: StatModifier.Increased(StatType.Stamina, NaturalSelectionStamina))),
        new(Core.Heroes.Vigour.Abilities.LightshapersWard.Buff),
        new(Core.Heroes.Vigour.Talents.CeremonyOfLight.Buff),
        new(Core.Heroes.Vigour.Abilities.LuminousBarrier.Residual),

        new(Core.Heroes.Aeona.Talents.ResonantFate.Reduction),

        new(Core.Heroes.Helena.Talents.MartialCommand.PartyBuff),
        new(Core.Heroes.Helena.Abilities.GrandMelee.FriendlyAura),
    ];

    public static PartyBuff? Find(int logId) => All.FirstOrDefault(b => b.LogId == logId);
}
