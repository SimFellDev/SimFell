using FellowshipSim.Core.Import;

namespace FellowshipSim.UI.Build;

public readonly record struct GearChoice(int Tempers, int ItemLevel, GearRarity Rarity)
{
    public static GearChoice TopDrop { get; } = new(BuildEditor.DefaultTempers, GameGearData.TopItemLevel, GearRarity.Regal);

    public int MaxTempers => Rarity == GearRarity.Legendary ? BuildEditor.DefaultTempers : GearLevels.MaxTempers(ItemLevel, Rarity);

    public GearChoice WithTempers(int tempers) => this with { Tempers = Math.Clamp(tempers, 0, MaxTempers) };

    public GearChoice At(int itemLevel, GearRarity rarity)
    {
        var changed = this with { ItemLevel = itemLevel, Rarity = rarity };
        return changed with { Tempers = Tempers >= MaxTempers ? changed.MaxTempers : Math.Min(Tempers, changed.MaxTempers) };
    }

    public BagItem For(GearItem item)
    {
        var drops = item.Drops(ItemLevel, Rarity);
        var itemLevel = drops ? ItemLevel : item.ItemLevel;
        var rarity = drops ? Rarity : item.Rarity;
        return new BagItem(item.Id, Math.Min(Tempers, item.MaxTempersAt(itemLevel, rarity)), itemLevel, rarity);
    }
}
