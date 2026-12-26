namespace FellowshipSim.Core.Import;

public sealed record GearPiece(GearSlot Slot, int ItemId, int Tempers, int ItemLevel = 0, GearRarity Rarity = default)
{
    public int ItemLevel { get; init; } = ItemLevel > 0 ? ItemLevel : TopDrops.ItemLevelOf(ItemId);

    public GearRarity Rarity { get; init; } = Rarity != default ? Rarity : TopDrops.RarityOf(ItemId);

    public BagItem ToBagItem() => new(ItemId, Tempers, ItemLevel, Rarity);
}
