using FellowshipSim.Core.Import;

namespace FellowshipSim.Core.Customization.ProtectiveEnchants;

public partial class TheOak : ProtectiveEnchant
{
    public const int EffectId = 2852;

    public static readonly AuraDef Buff = AuraDef.Effect(ProtectiveEnchantName, EffectId,
        modifiers: StatModifier.Increased(StatType.Armor, Constants.ArmorMultiplier));

    public override int Id => ProtectiveEnchantId;
    public override string Name => ProtectiveEnchantName;

    public override void Bind(Hero hero) => hero.PassiveAuras.Add(Buff);

    public static double BaseArmor(CharacterBuild build) => On(build) ? build.SheetArmor() / Constants.ArmorMultiplier : build.SheetArmor();

    public static double SheetArmor(CharacterBuild build, double baseArmor) => On(build) ? baseArmor * Constants.ArmorMultiplier : baseArmor;

    private static bool On(CharacterBuild build) => build.Augmentations.Any(a => Catalog.CreateAugmentation(a.Id, a.Rank) is TheOak);
}
