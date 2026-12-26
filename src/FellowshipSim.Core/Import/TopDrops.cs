namespace FellowshipSim.Core.Import;

public static class TopDrops
{
    private static readonly IReadOnlySet<int> LegendaryIds = GameGearData.Items.SelectMany(h => h.Value).Where(i => i.Legendary).Select(i => i.Id).ToHashSet();

    public static IReadOnlyList<GearRarity> LegendaryRarity { get; } = [GearRarity.Legendary];

    public static IReadOnlyList<GearRarity> OtherRarities { get; } = [.. GameGearData.MaxTempers.Keys.Where(r => r != GearRarity.Legendary).Order()];

    public static int ItemLevelOf(int itemId) => LegendaryIds.Contains(itemId) ? GameGearData.TopLegendaryItemLevel : GameGearData.TopItemLevel;

    public static GearRarity RarityOf(int itemId) => LegendaryIds.Contains(itemId) ? GearRarity.Legendary : OtherRarities[^1];
}
