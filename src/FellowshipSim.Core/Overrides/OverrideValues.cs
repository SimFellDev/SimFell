using FellowshipSim.Core.Customization.Gems;

namespace FellowshipSim.Core.Overrides;

public static class OverrideValues
{
    public static IReadOnlyList<TunedValue> All { get; } = [.. TunedValues.All, .. GemValues()];

    private static IEnumerable<TunedValue> GemValues() =>
        from color in Enum.GetValues<GemColor>()
        let gem = Gem.Create(color)
        from node in gem.Tree
        from value in node.Values.Keys
        select TunedValue.OfGemNode(gem.GetType(), node, value);
}
