namespace FellowshipSim.Core.Import;

public sealed record RunReward(League League, int Difficulty)
{
    private RunRewardTable Table => RunRewards.Tables[League];

    public RollItemLevels? ItemLevels => Table.ItemLevel?.At(Difficulty);

    public int? LegendaryItemLevel => Table.LegendaryItemLevel?.WholeAt(Difficulty);

    public RollItemLevels? ItemLevelIncreases => Table.ItemLevelIncrease?.At(Difficulty);

    public int? ItemLevelCap => Table.ItemLevelCap?.WholeAt(Difficulty);

    public IReadOnlyDictionary<GearRarity, double> RarityWeights =>
        Table.RarityWeights.Keys.Where(r => Table.RarityWeights[r].At(Difficulty) > 0).ToDictionary(r => r, r => Table.RarityWeights[r].At(Difficulty));

    public static RunReward For(League league, int difficulty) => RunRewards.Tables[league].Difficulties.Contains(difficulty)
        ? new RunReward(league, difficulty)
        : throw new ArgumentOutOfRangeException(nameof(difficulty), difficulty, $"{league} has no difficulty {difficulty}.");

    public GearRolls RollsIn(LevelType levelType)
    {
        var rolls = Table.GearRollsByLevelType.GetValueOrDefault(levelType, Table.GearRolls);
        return rolls with { Low = rolls.Low + (Table.ExtraGearRolls?.WholeAt(Difficulty) ?? 0) };
    }

    public int ItemLevelOf(GearRoll roll, GearRarity rarity, int lowestItemLevel)
    {
        if (rarity == GearRarity.Legendary && LegendaryItemLevel is { } legendary) return legendary;
        if (ItemLevels is { } levels) return levels.Of(roll);
        var raised = lowestItemLevel + (ItemLevelIncreases?.Of(roll) ?? 0);
        return Math.Min(raised, ItemLevelCap ?? raised);
    }
}
