using FellowshipSim.Core.Import;

namespace FellowshipSim.UI.Build;

public sealed record BagEntry(GearItem Item, BagItem Held)
{
    public int Tempers => Held.Tempers;

    public int MaxTempers => Item.MaxTempersAt(Held.ItemLevel, Held.Rarity);
}
