using FellowshipSim.Core.Customization;

namespace FellowshipSim.Engine.Ranking;

public sealed record CustomizationOptions(IReadOnlySet<CustomizationKind> Kinds, IReadOnlyList<int?>? GemTiers = null,
    int MostRounds = CustomizationOptions.DefaultMostRounds, int MostEstimates = CustomizationOptions.DefaultMostEstimates)
{
    public const int DefaultMostRounds = 20;

    public const int DefaultMostEstimates = 60;

    public static CustomizationOptions Every { get; } = new(CustomizationKinds.All);

    public IReadOnlySet<ModifierKind> ModifierKinds => Kinds.Select(CustomizationKinds.ModifierKindOf).OfType<ModifierKind>().ToHashSet();
}
