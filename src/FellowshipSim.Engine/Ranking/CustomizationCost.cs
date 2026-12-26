namespace FellowshipSim.Engine.Ranking;

public readonly record struct CustomizationCost(int Gold, int EternalSouldust, int EternalGodstone, int EternalAether)
{
    public const int ModifierGold = 1_000;

    public const int ModifierEternalCurrency = 1;

    public const int GemColorGold = 100;

    public const int GemColorEternalAether = 1;

    public static CustomizationCost operator +(CustomizationCost left, CustomizationCost right) => new(left.Gold + right.Gold,
        left.EternalSouldust + right.EternalSouldust, left.EternalGodstone + right.EternalGodstone, left.EternalAether + right.EternalAether);

    public static CustomizationCost Of(IReadOnlyList<CustomizationCount> added) => added.Aggregate(new CustomizationCost(), (sum, count) => sum + Of(count));

    private static CustomizationCost Of(CustomizationCount added)
    {
        var gold = added.Count * ModifierGold;
        var currency = added.Count * ModifierEternalCurrency;
        return added.Kind switch
        {
            CustomizationKind.StatEnchants or CustomizationKind.Glyphs => new(gold, currency, 0, 0),
            CustomizationKind.Sigils or CustomizationKind.Aspects => new(gold, 0, currency, 0),
            CustomizationKind.GemPower => new(gold, 0, 0, currency),
            CustomizationKind.Gems => new(added.Count * GemColorGold, 0, 0, added.Count * GemColorEternalAether),
            _ => throw new ArgumentOutOfRangeException(nameof(added), added.Kind, "A protective enchant comes from a random reroll."),
        };
    }
}
