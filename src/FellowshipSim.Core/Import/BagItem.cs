namespace FellowshipSim.Core.Import;

public sealed record BagItem(int ItemId, int Tempers, int ItemLevel = 0, GearRarity Rarity = default)
{
    public int ItemLevel { get; init; } = ItemLevel > 0 ? ItemLevel : TopDrops.ItemLevelOf(ItemId);

    public GearRarity Rarity { get; init; } = Rarity != default ? Rarity : TopDrops.RarityOf(ItemId);

    public GearPiece In(GearSlot slot) => new(slot, ItemId, Tempers, ItemLevel, Rarity);

    public bool IsAtLeast(BagItem other) => ItemLevel >= other.ItemLevel && Rarity >= other.Rarity && Tempers >= other.Tempers;
}
