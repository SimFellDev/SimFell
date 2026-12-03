namespace FellowshipSim.Core.Customization.ProtectiveEnchants;

public partial class TheDune : ProtectiveEnchant
{
    public const int BuffEffectId = 2855;

    public const double MagicalIncomingDamageMultiplier = 0.6;

    public const double HelenaMagicalIncomingDamageMultiplier = 0.75;

    public const double MeikoMagicalIncomingDamageMultiplier = 0.85;

    public const double XavianMagicalIncomingDamageMultiplier = 0.85;

    public const double AeonaMagicalIncomingDamageMultiplier = 0.8;

    public const double VigourSylvieMagicalIncomingDamageMultiplier = 0.5;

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
