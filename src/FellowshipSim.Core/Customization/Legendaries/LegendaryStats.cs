using FellowshipSim.Core.Overrides;

namespace FellowshipSim.Core.Customization.Legendaries;

public static partial class LegendaryStats
{
    public const int StrandOfEternityEffectId = 3087;
    public const double StrandOfEternityRecovery = 1.1;
    public const int MoteOfCreationEffectId = 3085;
    public const double MoteOfCreationPrimaryStat = 0.1;

    public const int BloodOfTheUndyingStatId = 790;
    public const int BloodOfTheUndyingEffectId = 3366;
    public const double BloodOfTheUndyingMaxHealth = 1.1;

    public sealed partial class Tuning : RecordTuning;

    public static readonly AuraDef BloodOfTheUndying = AuraDef.Tuned(t => AuraDef.Effect("Blood of the Undying", BloodOfTheUndyingEffectId,
        modifiers: StatModifier.Increased(StatType.MaxHealth, t.Of<Tuning>().BloodOfTheUndyingMaxHealth)));

    public static readonly AuraDef StrandOfEternity = AuraDef.Tuned(t => AuraDef.Effect("Strand of Eternity", StrandOfEternityEffectId,
        modifiers: StatModifier.Increased(StatType.CooldownRecovery, t.Of<Tuning>().StrandOfEternityRecovery)));

    public static readonly AuraDef MoteOfCreation = AuraDef.Tuned(t => AuraDef.Effect("Mote of Creation", MoteOfCreationEffectId,
        modifiers: StatModifier.Add(StatType.PrimaryAttributeMultiplier, t.Of<Tuning>().MoteOfCreationPrimaryStat)));
}
