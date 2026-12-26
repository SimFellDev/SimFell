using FellowshipSim.Core.Customization;

namespace FellowshipSim.Core.Import;

public static class GearLevels
{
    public static IReadOnlyList<int> Of(GearKind kind, bool legendary) => legendary
        ? Steps(GameGearData.FirstLegendaryItemLevel, GameGearData.TopLegendaryItemLevel)
        : Steps(GameGearData.FirstItemLevels[kind], GameGearData.TopItemLevel);

    private static IReadOnlyList<int> Steps(int first, int top) =>
        [.. Enumerable.Range(1, top / GameGearData.ItemLevelStep).Select(i => i * GameGearData.ItemLevelStep).Where(l => l >= first)];

    public static int At(IReadOnlyList<int> amounts, int itemLevel) => amounts[Math.Clamp(itemLevel / GameGearData.ItemLevelStep, 1, amounts.Count) - 1];

    public static int MaxTempers(int itemLevel, GearRarity rarity) => At(GameGearData.MaxTempers[rarity], itemLevel);

    public static int HighestMaxTempers(GearRarity rarity) => GameGearData.MaxTempers[rarity].Max();

    public static int StatEnchantRating(int itemLevel) => At(GameGearData.StatEnchantRatings, itemLevel);

    public static bool Takes(ModifierKind kind, int itemLevel) => itemLevel >= GameGearData.ModifierItemLevels[kind];

    public static GearRarity? RarityOfQuality(int quality) => GameGearData.RarityOfQuality.TryGetValue(quality, out var rarity) ? rarity : null;
}
