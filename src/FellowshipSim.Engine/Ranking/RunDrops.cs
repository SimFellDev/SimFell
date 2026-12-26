using FellowshipSim.Core.Import;

namespace FellowshipSim.Engine.Ranking;

public sealed class RunDrops
{
    private readonly RunReward _reward;

    private readonly IReadOnlySet<GearKind>? _lowestKinds;

    public RunDrops(CharacterBuild worn, DungeonRun run)
    {
        _reward = run.Reward;
        RarityWeights = run.RarityWeights;
        if (!run.RaisesTheLowestSlot) return;
        var levels = GearSlots.All.ToDictionary(s => s, s => worn.Gear.FirstOrDefault(p => p.Slot == s)?.ItemLevel ?? 0);
        LowestItemLevel = levels.Values.Min();
        LowestSlots = [.. GearSlots.All.Where(s => levels[s] == LowestItemLevel)];
        _lowestKinds = LowestSlots.Select(GearSlots.Kind).ToHashSet();
    }

    public IReadOnlyDictionary<GearRarity, double> RarityWeights { get; }

    public int LowestItemLevel { get; }

    public IReadOnlyList<GearSlot> LowestSlots { get; } = [];

    public ItemDrop? Of(GearItem item, GearRoll roll, GearRarity rarity)
    {
        var level = ItemLevelOf(roll, rarity);
        return _lowestKinds?.Contains(item.Kind) != false && level >= RunRewards.StartItemLevels.GetValueOrDefault(item.Kind) && item.Drops(level, rarity)
            ? new ItemDrop(item.Id, rarity, level)
            : null;
    }

    public IReadOnlyList<ItemDrop> Of(GearItem item) =>
        [.. Enum.GetValues<GearRoll>().SelectMany(roll => RarityWeights.Keys.Select(rarity => Of(item, roll, rarity))).OfType<ItemDrop>().Distinct()];

    public int ItemLevelOf(GearRoll roll, GearRarity rarity) => _reward.ItemLevelOf(roll, rarity, LowestItemLevel);
}
