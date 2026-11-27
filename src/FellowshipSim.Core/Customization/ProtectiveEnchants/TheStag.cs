namespace FellowshipSim.Core.Customization.ProtectiveEnchants;

/// <summary>
/// Protective enchant 58: "While your defensive ability is active, you gain movement speed and damage reduction." Its ability
/// 2081 (<c>GA_Perk_Passive_DamageReductionOrMoveSpeed</c>) waits for an effect of the hero's own with its hero row's tag
/// (ubergraph offsets 2636 and 3263; Helena's <c>Warmaster.DefenceBuff.Buff</c>), then applies <see cref="TankBuff"/> to a
/// tank (<c>GetHeroRole() == 0</c>, offsets 150 to 195) and <see cref="Buff"/> to any other role (offsets 476 to 926), which
/// ends with the trigger effect (offsets 243 and 2250). A replay takes both from the log's events (the replay's aura sync of
/// the hero's declared auras). In a sim neither is applied: the hero rows' tags are not in the export (Hero To Data Map).
/// </summary>
public partial class TheStag : ProtectiveEnchant
{
    /// <summary>Effect 2862 "The Stag's Instinct" (<c>GE_Perk_DamageReductionOrMoveSpeed_BuffDurational</c>), a tank's.</summary>
    public const int TankBuffEffectId = 2862;

    /// <summary>Effect 2863 "The Stag's Instinct" (<c>GE_Perk_DamageReductionOrMoveSpeed_Buff</c>), every other role's.</summary>
    public const int BuffEffectId = 2863;

    /// <summary>
    /// Effect 2862's IncomingDamageMultiplier MultiplyCompound: row <c>Perk.DamageReductionOrMoveSpeed.Tank.IncomingDamageReduction</c>.
    /// Logs: magic hits on Helena under 1002862 have a median engine over log ratio of 1.136 (2,573 hits, 18 fights) and on
    /// Meiko 1.137 (2,241 hits, 16 fights), against 1.000 and 1.082 without it.
    /// </summary>
    public const double TankIncomingDamageMultiplier = 0.88;

    /// <summary>Effect 2862's fixed duration: row <c>Perk.DamageReductionOrMoveSpeed.Durational.Duration</c> (HasDuration).</summary>
    public const double TankBuffDuration = 8.0;

    /// <summary>
    /// Effect 2863's IncomingDamageMultiplier MultiplyCompound: row <c>Perk.DamageReductionOrMoveSpeed.Healer.IncomingDamageReduction</c>.
    /// Logs: Aeona's hits under 1002863 peak at an engine over log ratio of 1.25 (263 of 964 hits, 8 fights).
    /// </summary>
    public const double IncomingDamageMultiplier = 0.8;

    /// <summary>The tank's buff, 8 seconds.</summary>
    public static readonly AuraDef TankBuff = AuraDef.Effect("The Stag's Instinct", TankBuffEffectId, TankBuffDuration,
        modifiers: StatModifier.More(StatType.IncomingDamageMultiplier, TankIncomingDamageMultiplier));

    /// <summary>Any other role's buff, while the trigger effect lasts.</summary>
    public static readonly AuraDef Buff = AuraDef.Effect("The Stag's Instinct", BuffEffectId,
        modifiers: StatModifier.More(StatType.IncomingDamageMultiplier, IncomingDamageMultiplier));

    public override int Id => ProtectiveEnchantId;
    public override string Name => ProtectiveEnchantName;
}
