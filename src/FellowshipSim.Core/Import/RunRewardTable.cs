namespace FellowshipSim.Core.Import;

public sealed record RunRewardTable
{
    public required IReadOnlyList<RewardLeague> Leagues { get; init; }

    public required IReadOnlyList<LevelType> LevelTypes { get; init; }

    public required GearRolls GearRolls { get; init; }

    public IReadOnlyDictionary<LevelType, GearRolls> GearRollsByLevelType { get; init; } = new Dictionary<LevelType, GearRolls>();

    public RewardCurve? ExtraGearRolls { get; init; }

    public RollCurves? ItemLevel { get; init; }

    public RewardCurve? LegendaryItemLevel { get; init; }

    public RollCurves? ItemLevelIncrease { get; init; }

    public RewardCurve? ItemLevelCap { get; init; }

    public IReadOnlyDictionary<GearRarity, RewardCurve> RarityWeights { get; init; } = new Dictionary<GearRarity, RewardCurve>();

    public IReadOnlyList<int> Difficulties => [.. Leagues.SelectMany(l => l.Difficulties)];
}
