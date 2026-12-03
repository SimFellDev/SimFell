namespace FellowshipSim.Core.Customization.Legendaries;

public static class LegendaryStats
{
    public const int StrandOfEternityEffectId = 3087;
    public const double StrandOfEternityRecovery = 1.1;
    public const int MoteOfCreationEffectId = 3085;
    public const double MoteOfCreationPrimaryStat = 0.1;

    public const int BloodOfTheUndyingStatId = 790;
    public const int BloodOfTheUndyingEffectId = 3366;
    public const double BloodOfTheUndyingMaxHealth = 1.1;

    public static readonly AuraDef BloodOfTheUndying = AuraDef.Effect("Blood of the Undying", BloodOfTheUndyingEffectId,
        modifiers: StatModifier.Increased(StatType.MaxHealth, BloodOfTheUndyingMaxHealth));

    public static readonly AuraDef StrandOfEternity = AuraDef.Effect("Strand of Eternity", StrandOfEternityEffectId,
        modifiers: StatModifier.Increased(StatType.CooldownRecovery, StrandOfEternityRecovery));

    public static readonly AuraDef MoteOfCreation = AuraDef.Effect("Mote of Creation", MoteOfCreationEffectId,
        modifiers: StatModifier.Add(StatType.PrimaryAttributeMultiplier, MoteOfCreationPrimaryStat));
}
