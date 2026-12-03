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

    public static double BaseArmor(CharacterBuild build) =>
        build.Augmentations.Any(a => Catalog.CreateAugmentation(a.Id, a.Rank) is TheOak) ? build.Armor / Constants.ArmorMultiplier : build.Armor;
}
