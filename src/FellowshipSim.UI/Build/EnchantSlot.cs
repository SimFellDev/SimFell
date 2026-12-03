using FellowshipSim.Core.Customization.ProtectiveEnchants;

namespace FellowshipSim.UI.Build;

public enum EnchantSlot { StatEnchants, Gems, Aspects, Sigils, Glyphs, Protective }

public static class EnchantSlots
{
    public const int ArmorPieces = 6;

    public const int OtherPieces = 7;

    public const int SlotsPerPiece = 3;

    public const int MostOfAKindPerPiece = 2;

    public const int Total = SlotsPerPiece * (ArmorPieces + OtherPieces);

    public const int WeaponSigils = 2;
    public const int WeaponStatEnchants = 2;
    public const int WeaponAspects = 1;

    public const double RatingPerStatEnchant = 6;

    public static int Limit(EnchantSlot slot, bool weapon) => slot switch
    {
        EnchantSlot.StatEnchants => 26 + (weapon ? WeaponStatEnchants : 0),
        EnchantSlot.Gems => 26,
        EnchantSlot.Aspects => 12 + (weapon ? WeaponAspects : 0),
        EnchantSlot.Sigils => 12 + (weapon ? WeaponSigils : 0),
        EnchantSlot.Glyphs => 12,
        _ => ProtectiveEnchant.MaxPerBuild,
    };

    public static int TotalLimit(bool weapon) => Total + (weapon ? WeaponSigils + WeaponStatEnchants + WeaponAspects : 0);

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
