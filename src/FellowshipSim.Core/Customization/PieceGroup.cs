using FellowshipSim.Core.Import;

namespace FellowshipSim.Core.Customization;

public readonly record struct PieceGroup(bool Armor, int ModifierSlots, int ItemLevel, int Pieces)
{
    public int Slots => ModifierSlots * Pieces;

    public int StatEnchantRating => GearLevels.StatEnchantRating(ItemLevel);

    public bool Takes(EnchantSlot kind) => (Armor || kind is EnchantSlot.StatEnchants or EnchantSlot.Gems) && GearLevels.Takes(EnchantSlots.KindOf(kind), ItemLevel);

    public int Limit(EnchantSlot kind) => Takes(kind) ? Math.Min(EnchantSlots.MostOfAKindPerPiece, ModifierSlots) * Pieces : 0;
}
