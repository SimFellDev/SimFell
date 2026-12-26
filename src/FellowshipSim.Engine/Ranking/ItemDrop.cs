using FellowshipSim.Core.Import;

namespace FellowshipSim.Engine.Ranking;

public readonly record struct ItemDrop(int ItemId, GearRarity Rarity, int ItemLevel)
{
    public GearPiece In(GearSlot slot, int tempers) => new(slot, ItemId, tempers, ItemLevel, Rarity);
}
