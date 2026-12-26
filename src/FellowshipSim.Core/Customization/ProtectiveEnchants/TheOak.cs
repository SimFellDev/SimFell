using FellowshipSim.Core.Import;
using FellowshipSim.Core.Overrides;

namespace FellowshipSim.Core.Customization.ProtectiveEnchants;

public partial class TheOak : ProtectiveEnchant
{
    public const int EffectId = 2852;

    public static readonly AuraDef Buff = AuraDef.Tuned(t => AuraDef.Effect(ProtectiveEnchantName, EffectId,
        modifiers: StatModifier.Increased(StatType.Armor, t.Of<Tuning>().ArmorMultiplier)));

    public override int Id => ProtectiveEnchantId;
    public override string Name => ProtectiveEnchantName;

    public override void Bind(Hero hero) => hero.PassiveAuras.Add(Buff);

    public static double BaseArmor(CharacterBuild build) => On(build) ? build.SheetArmor() / Tunings.Default.Of<Tuning>().ArmorMultiplier : build.SheetArmor();

    public static double SheetArmor(CharacterBuild build, double baseArmor) => On(build) ? baseArmor * Tunings.Default.Of<Tuning>().ArmorMultiplier : baseArmor;

    private static bool On(CharacterBuild build) => build.Augmentations.Any(a => Catalog.CreateAugmentation(a.Id, a.Rank) is TheOak);
}
