namespace FellowshipSim.Core.Customization.ProtectiveEnchants;

/// <summary>
/// Protective enchant 63: "Your defensive ability heals you and grants damage reduction for a time." Its ability 2076
/// (<c>GA_Perk_Passive_InstantHealDamageReductionBuff</c>) waits for the commit of a hero ability with its hero row's tag
/// (ubergraph offset 1084; Elarion's <c>Bowguy.InstantMarkTarget.Ability</c>) and applies effect 2857 "The Wolf's Guile"
/// for <see cref="ProtectiveEnchantDuration"/> s (<c>Perk.InstantHealDamageReduction.Duration</c>, offset 369):
/// IncomingDamageMultiplier MultiplyCompound by the row's tier (offset 189), with a heal of the tier's share of max health
/// (effect 2856). A replay applies and removes the aura at the log's events of it (<see cref="Hero.LoggedSituationalAuras"/>).
/// In a sim it is not applied: the hero rows' tags are not in the export (Hero To Data Map).
/// </summary>
public partial class TheWolf : ProtectiveEnchant
{
    /// <summary>Effect 2857 "The Wolf's Guile" (<c>GE_Perk_InstantHealDamageReductionBuff_Buff</c>).</summary>
    public const int BuffEffectId = 2857;

    /// <summary>Row <c>Perk.InstantHealDamageReduction.Big.IncomingDamageScaler</c> (Meiko's tier).</summary>
    public const double BigIncomingDamageMultiplier = 0.85;

    /// <summary>Row <c>Perk.InstantHealDamageReduction.Medium.IncomingDamageScaler</c> (Mara's tier).</summary>
    public const double MediumIncomingDamageMultiplier = 0.88;

    /// <summary>
    /// Row <c>Perk.InstantHealDamageReduction.Small.IncomingDamageScaler</c> (Helena, Xavian, Elarion, Vigour and Sylvie).
    /// Logs: Elarion's hits under 1002857 have a median engine over log ratio of 1.111 on magic hits and 1.115 on physical
    /// ones (184 and 417 hits, 25 fights).
    /// </summary>
    public const double SmallIncomingDamageMultiplier = 0.9;

    /// <summary>Row <c>Perk.InstantHealDamageReduction.XSmall.IncomingDamageScaler</c> (Aeona's tier).</summary>
    public const double XSmallIncomingDamageMultiplier = 0.94;

    /// <summary>
    /// The tier of each hero's row in the ability's Hero To Data Map, by hero name. The export has no such map (the
    /// extractor's open issue), so the rows read are written here; a hero with no row read has no aura.
    /// </summary>
    public static readonly IReadOnlyDictionary<string, double> MultiplierByHero = new Dictionary<string, double>
    {
        ["Meiko"] = BigIncomingDamageMultiplier,
        ["Mara"] = MediumIncomingDamageMultiplier,
        ["Helena"] = SmallIncomingDamageMultiplier,
        ["Xavian"] = SmallIncomingDamageMultiplier,
        ["Elarion"] = SmallIncomingDamageMultiplier,
        ["Vigour"] = SmallIncomingDamageMultiplier,
        ["Sylvie"] = SmallIncomingDamageMultiplier,
        ["Aeona"] = XSmallIncomingDamageMultiplier,
    };

    /// <summary>The hero's aura of effect 2857 with its tier's value; null for a hero with no row read.</summary>
    public static AuraDef? BuffOf(string heroName) => MultiplierByHero.TryGetValue(heroName, out double multiplier)
        ? AuraDef.Effect("The Wolf's Guile", BuffEffectId, ProtectiveEnchantDuration,
            modifiers: StatModifier.More(StatType.IncomingDamageMultiplier, multiplier))
        : null;

    public override int Id => ProtectiveEnchantId;
    public override string Name => ProtectiveEnchantName;

    public override void Bind(Hero hero)
    {
        if (BuffOf(hero.Record.Name) is not { } buff) return;
        hero.Register(buff);
        hero.LoggedSituationalAuras.Add(buff);
    }
}
