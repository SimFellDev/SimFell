using FellowshipSim.Core.Customization.ProtectiveEnchants;
using FellowshipSim.Core.Customization.StatEnchants;

namespace FellowshipSim.Core.Customization;

public static class EnchantSlots
{
    public const int MostOfAKindPerPiece = 2;

    public const int WeaponSigils = 2;
    public const int WeaponStatEnchants = 2;
    public const int WeaponAspects = 1;

    public const int RatingPerStatEnchant = StatEnchant.RatingPerEnchant;

    public static int Limit(EnchantSlot slot, GearCapacity capacity) => slot == EnchantSlot.Protective
        ? capacity.NecklaceTree ? ProtectiveEnchant.MaxPerBuild : 0
        : GearFit.GearLimit(slot, capacity) + GearFit.WeaponLimit(slot, capacity);

    public static int WeaponTotal(GearCapacity capacity) => GearFit.Kinds.Sum(k => GearFit.WeaponLimit(k, capacity));

    public static int TotalLimit(GearCapacity capacity) => capacity.Slots + WeaponTotal(capacity);

    public static EnchantSlot Of(ModifierKind kind) => kind switch
    {
        ModifierKind.StatEnchant => EnchantSlot.StatEnchants,
        ModifierKind.GemPower => EnchantSlot.Gems,
        ModifierKind.Glyph => EnchantSlot.Glyphs,
        ModifierKind.Sigil => EnchantSlot.Sigils,
        _ => EnchantSlot.Aspects,
    };

    public static ModifierKind KindOf(EnchantSlot slot) => slot switch
    {
        EnchantSlot.StatEnchants => ModifierKind.StatEnchant,
        EnchantSlot.Gems => ModifierKind.GemPower,
        EnchantSlot.Glyphs => ModifierKind.Glyph,
        EnchantSlot.Sigils => ModifierKind.Sigil,
        EnchantSlot.Aspects => ModifierKind.Aspect,
        _ => throw new ArgumentOutOfRangeException(nameof(slot), slot, "Protective enchants are not on gear."),
    };

    public static string Name(EnchantSlot slot) => slot switch
    {
        EnchantSlot.StatEnchants => "stat enchants",
        EnchantSlot.Gems => "gem power bonuses",
        EnchantSlot.Aspects => "aspect ranks",
        EnchantSlot.Sigils => "sigil ranks",
        EnchantSlot.Glyphs => "glyph ranks",
        _ => "protective enchants",
    };
}
