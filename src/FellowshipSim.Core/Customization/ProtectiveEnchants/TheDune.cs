namespace FellowshipSim.Core.Customization.ProtectiveEnchants;

/// <summary>
/// Protective enchant 55: "Your defensive ability further reduces Magic Damage taken while active." Its ability 2075
/// (<c>GA_Perk_Passive_MagicDamageReductionBuff</c>) waits for an effect of the hero's own with its hero row's tag (ubergraph
/// offsets 2177 and 2804; Elarion's <c>Bowguy.SelfDefenceBuff.Buff</c>, Celestial Veil) and applies effect 2855 "The Dune's
/// Grace" until that effect ends (offsets 15 and 1791): MagicalIncomingDamageMultiplier MultiplyCompound by the row's
/// <c>SetByCaller.DamageReduction</c> (offsets 362 and 408). A replay applies and removes the aura at the log's events of it
/// (<see cref="Hero.LoggedSituationalAuras"/>): the sync at the hero's casts left it off at 74 of the magic hits on Vigour
/// and Sylvie under the log's aura, each at 2.000 of the log's damage after mitigation. In a sim it is not applied: the hero
/// rows' tags are not in the export.
/// </summary>
public partial class TheDune : ProtectiveEnchant
{
    /// <summary>Effect 2855 "The Dune's Grace" (<c>GE_Perk_MagicDamageReductionBuff_Buff</c>).</summary>
    public const int BuffEffectId = 2855;

    /// <summary>
    /// Row <c>Perk.MagicDamageReductionBuff.AddditionalMagicReduction</c>, the rows of Elarion and Mara. Logs: magic hits on
    /// Mara under 1002855 have a median engine over log ratio of 1.667 and physical ones 1.000 (144 and 50 hits); on Elarion
    /// 2.778 with Celestial Veil's own × 0.6 (260 hits).
    /// </summary>
    public const double MagicalIncomingDamageMultiplier = 0.6;

    /// <summary>Row <c>Perk.MagicDamageReductionBuff.Warmaster.AddditionalMagicReduction</c> (Helena).</summary>
    public const double HelenaMagicalIncomingDamageMultiplier = 0.75;

    /// <summary>Row <c>Perk.MagicDamageReductionBuff.Meiko.AddditionalMagicReduction</c>.</summary>
    public const double MeikoMagicalIncomingDamageMultiplier = 0.85;

    /// <summary>Row <c>Perk.MagicDamageReductionBuff.Sune.AddditionalMagicReduction</c> (Xavian).</summary>
    public const double XavianMagicalIncomingDamageMultiplier = 0.85;

    /// <summary>Row <c>Perk.MagicDamageReductionBuff.Lisa.AddditionalMagicReduction</c> (Aeona).</summary>
    public const double AeonaMagicalIncomingDamageMultiplier = 0.8;

    /// <summary>
    /// Row <c>Perk.MagicDamageReductionBuff.VigorMosse.AdditionalMagicReduction</c> (Vigour and Sylvie). Logs: magic hits under
    /// 1002855 have a median engine over log ratio of 2.000 on Vigour (104 hits) and Sylvie (240), physical ones 1.00.
    /// </summary>
    public const double VigourSylvieMagicalIncomingDamageMultiplier = 0.5;

    /// <summary>
    /// The value of each hero's row in the ability's Hero To Data Map, by hero name. The export has no such map (the
    /// extractor's open issue), so the rows read are written here; a hero with no row read has no aura.
    /// </summary>
    public static readonly IReadOnlyDictionary<string, double> MultiplierByHero = new Dictionary<string, double>
    {
        ["Helena"] = HelenaMagicalIncomingDamageMultiplier,
        ["Meiko"] = MeikoMagicalIncomingDamageMultiplier,
        ["Xavian"] = XavianMagicalIncomingDamageMultiplier,
        ["Aeona"] = AeonaMagicalIncomingDamageMultiplier,
        ["Elarion"] = MagicalIncomingDamageMultiplier,
        ["Mara"] = MagicalIncomingDamageMultiplier,
        ["Vigour"] = VigourSylvieMagicalIncomingDamageMultiplier,
        ["Sylvie"] = VigourSylvieMagicalIncomingDamageMultiplier,
    };

    /// <summary>The hero's aura of effect 2855 with its row's value; null for a hero with no row read.</summary>
    public static AuraDef? BuffOf(string heroName) => MultiplierByHero.TryGetValue(heroName, out double multiplier)
        ? AuraDef.Effect("The Dune's Grace", BuffEffectId, modifiers: StatModifier.More(StatType.MagicalIncomingDamageMultiplier, multiplier))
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
