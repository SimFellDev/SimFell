namespace FellowshipSim.Core.Customization.Gems;

public sealed record GemItem(int Id, string Name, GemColor Color, int Power)
{
    public const int Sockets = 4;

    public const int GearBonusPower = 100;

    public const int SmallPower = 150;
    public const int LargePower = 250;
    public const int SplendidPower = 350;
    public const int FlawlessPower = 500;

    public static IReadOnlyList<GemItem> All { get; } =
    [
        new(22, "Small Amethyst", GemColor.Amethyst, SmallPower),
        new(27, "Small Diamond", GemColor.Diamond, SmallPower),
        new(32, "Small Emerald", GemColor.Emerald, SmallPower),
        new(38, "Small Ruby", GemColor.Ruby, SmallPower),
        new(43, "Small Sapphire", GemColor.Sapphire, SmallPower),
        new(48, "Small Topaz", GemColor.Topaz, SmallPower),
        new(23, "Large Amethyst", GemColor.Amethyst, LargePower),
        new(28, "Large Diamond", GemColor.Diamond, LargePower),
        new(33, "Large Emerald", GemColor.Emerald, LargePower),
        new(39, "Large Ruby", GemColor.Ruby, LargePower),
        new(44, "Large Sapphire", GemColor.Sapphire, LargePower),
        new(49, "Large Topaz", GemColor.Topaz, LargePower),
        new(24, "Splendid Amethyst", GemColor.Amethyst, SplendidPower),
        new(29, "Splendid Diamond", GemColor.Diamond, SplendidPower),
        new(34, "Splendid Emerald", GemColor.Emerald, SplendidPower),
        new(40, "Splendid Ruby", GemColor.Ruby, SplendidPower),
        new(45, "Splendid Sapphire", GemColor.Sapphire, SplendidPower),
        new(50, "Splendid Topaz", GemColor.Topaz, SplendidPower),
        new(25, "Flawless Amethyst", GemColor.Amethyst, FlawlessPower),
        new(30, "Flawless Diamond", GemColor.Diamond, FlawlessPower),
        new(35, "Flawless Emerald", GemColor.Emerald, FlawlessPower),
        new(41, "Flawless Ruby", GemColor.Ruby, FlawlessPower),
        new(46, "Flawless Sapphire", GemColor.Sapphire, FlawlessPower),
        new(51, "Flawless Topaz", GemColor.Topaz, FlawlessPower),
    ];

    public static GemItem? Find(int id) => All.FirstOrDefault(g => g.Id == id);

    public static Dictionary<GemColor, double> PowerByColor(IEnumerable<int> socketed, IReadOnlyDictionary<GemColor, int> gearBonuses, double multiplier)
    {
        var power = new Dictionary<GemColor, double>();
        foreach (var gem in socketed.Select(Find).OfType<GemItem>()) power[gem.Color] = power.GetValueOrDefault(gem.Color) + gem.Power;
        foreach (var (color, count) in gearBonuses) power[color] = power.GetValueOrDefault(color) + count * GearBonusPower;
        foreach (var color in power.Keys.ToList())
        {
            if (power[color] <= 0) power.Remove(color);
            else power[color] = Math.Floor(power[color] * multiplier);
        }
        return power;
    }
}
