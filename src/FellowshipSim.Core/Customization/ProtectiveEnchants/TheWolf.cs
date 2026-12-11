namespace FellowshipSim.Core.Customization.ProtectiveEnchants;

public partial class TheWolf : ProtectiveEnchant
{
    public const int BuffEffectId = 2857;

    public const double BigIncomingDamageMultiplier = 0.85;

    public const double MediumIncomingDamageMultiplier = 0.88;

    public const double SmallIncomingDamageMultiplier = 0.9;

    public const double XSmallIncomingDamageMultiplier = 0.94;

    public static readonly IReadOnlyDictionary<string, double> MultiplierByHero = new Dictionary<string, double>
    {
        ["Meiko"] = BigIncomingDamageMultiplier,
        ["Rime"] = BigIncomingDamageMultiplier,
        ["Mara"] = MediumIncomingDamageMultiplier,
        ["Ardeos"] = MediumIncomingDamageMultiplier,
        ["Gunde"] = MediumIncomingDamageMultiplier,
        ["Tariq"] = MediumIncomingDamageMultiplier,
        ["Helena"] = SmallIncomingDamageMultiplier,
        ["Xavian"] = SmallIncomingDamageMultiplier,
        ["Elarion"] = SmallIncomingDamageMultiplier,
        ["Vigour"] = SmallIncomingDamageMultiplier,
        ["Sylvie"] = SmallIncomingDamageMultiplier,
        ["Aeona"] = XSmallIncomingDamageMultiplier,
    };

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
