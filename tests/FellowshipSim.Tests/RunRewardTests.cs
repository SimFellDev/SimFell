using FellowshipSim.Core.Import;
using FellowshipSim.Engine.Ranking;

namespace FellowshipSim.Tests;

public class RunRewardTests
{
    [Theory]
    [InlineData(1, 45, 60, 150)]
    [InlineData(5, 240, 255, 315)]
    [InlineData(7, 315, 315, 360)]
    [InlineData(21, 315, 315, 360)]
    [InlineData(50, 315, 315, 360)]
    public void Eternal_Item_Levels_Are_CT_EternalRunRewards_Gear_ItemLevel(int difficulty, int low, int high, int legendary)
    {
        var reward = RunReward.For(League.Eternal, difficulty);
        Assert.Equal(new RollItemLevels(low, high), reward.ItemLevels);
        Assert.Equal(legendary, reward.LegendaryItemLevel);
        Assert.Equal(low, reward.ItemLevelOf(GearRoll.Low, GearRarity.Epic, lowestItemLevel: 15));
        Assert.Equal(high, reward.ItemLevelOf(GearRoll.High, GearRarity.Epic, lowestItemLevel: 15));
        Assert.Equal(legendary, reward.ItemLevelOf(GearRoll.Low, GearRarity.Legendary, lowestItemLevel: 15));
    }

    [Theory]
    [InlineData(1, 75, 25, 0, 0, 0)]
    [InlineData(3, 0, 50, 50, 0, 0)]
    [InlineData(4, 0, 25, 75, 0, 0)]
    [InlineData(5, 0, 0, 75, 25, 0)]
    [InlineData(6, 0, 0, 25, 50, 0)]
    [InlineData(7, 0, 0, 0, 97, 3)]
    [InlineData(21, 0, 0, 0, 97, 3)]
    [InlineData(50, 0, 0, 0, 97, 3)]
    public void Eternal_Rarity_Weights_Are_CT_EternalRunRewards_Gear_Rarity(int difficulty, double uncommon, double rare, double epic, double regal, double legendary)
    {
        var weights = RunReward.For(League.Eternal, difficulty).RarityWeights;
        Assert.Equal([uncommon, rare, epic, regal, legendary], Enum.GetValues<GearRarity>().Select(r => weights.GetValueOrDefault(r)));
        Assert.All(weights.Values, w => Assert.True(w > 0));
    }

    [Theory]
    [InlineData(1, 2, 2, 1, 1)]
    [InlineData(5, 2, 2, 1, 1)]
    [InlineData(7, 2, 2, 1, 1)]
    [InlineData(20, 2, 2, 1, 1)]
    [InlineData(21, 3, 2, 2, 1)]
    [InlineData(30, 4, 2, 3, 1)]
    [InlineData(40, 5, 2, 4, 1)]
    [InlineData(50, 6, 2, 5, 1)]
    public void Eternal_Rolls_Are_The_Base_Rolls_Of_The_Level_Type_And_CT_EternalRunRewards_ExtraGearRolls(int difficulty, int dungeonLow, int dungeonHigh, int adventureLow, int adventureHigh)
    {
        var reward = RunReward.For(League.Eternal, difficulty);
        Assert.Equal(new GearRolls(dungeonLow, dungeonHigh), reward.RollsIn(LevelType.Dungeon));
        Assert.Equal(new GearRolls(adventureLow, adventureHigh), reward.RollsIn(LevelType.Adventure));
    }

    [Theory]
    [InlineData(14, 95, 5, 3)]
    [InlineData(19, 92.25, 7.5, 4)]
    [InlineData(27, 90, 10, 5)]
    public void Pinnacle_Rewards_Are_CT_PinnacleRunRewards(int difficulty, double regal, double legendary, int lowRolls)
    {
        var reward = RunReward.For(League.Pinnacle, difficulty);
        Assert.Equal(new RollItemLevels(315, 315), reward.ItemLevels);
        Assert.Equal(360, reward.LegendaryItemLevel);
        Assert.Equal(new Dictionary<GearRarity, double> { [GearRarity.Regal] = regal, [GearRarity.Legendary] = legendary }, reward.RarityWeights);
        Assert.Equal(new GearRolls(lowRolls, 2), reward.RollsIn(LevelType.Dungeon));
        Assert.Equal([LevelType.Dungeon], RunRewards.Tables[League.Pinnacle].LevelTypes);
    }

    [Theory]
    [InlineData(1, "Beginner", 15, 30, 300)]
    [InlineData(2, "Experienced", 30, 45, 300)]
    [InlineData(3, "Hardcore", 45, 45, 315)]
    public void Casual_Item_Level_Increases_Are_CT_CasualRunRewards(int difficulty, string league, int low, int high, int cap)
    {
        var reward = RunReward.For(League.Casual, difficulty);
        Assert.Equal(new RollItemLevels(low, high), reward.ItemLevelIncreases);
        Assert.Equal(cap, reward.ItemLevelCap);
        Assert.Empty(reward.RarityWeights);
        Assert.Equal(new GearRolls(1, 1), reward.RollsIn(LevelType.Adventure));
        Assert.Equal([LevelType.Adventure], RunRewards.Tables[League.Casual].LevelTypes);
        Assert.Equal(200 + low, reward.ItemLevelOf(GearRoll.Low, GearRarity.Epic, lowestItemLevel: 200));
        Assert.Equal(cap, reward.ItemLevelOf(GearRoll.High, GearRarity.Epic, lowestItemLevel: 295));
        Assert.Equal(league, RunRewards.Tables[League.Casual].Leagues.Single(l => l.Difficulties.Contains(difficulty)).Name);
    }

    [Fact]
    public void A_Difficulty_The_League_Lacks_Is_An_Error()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => RunReward.For(League.Pinnacle, 15));
        Assert.Throws<ArgumentOutOfRangeException>(() => RunReward.For(League.Eternal, 51));
    }

    [Fact]
    public void Item_Types_Start_To_Drop_At_ItemTypeStartsDropAtItemLevel()
    {
        Assert.Equal(new Dictionary<GearKind, int>
        {
            [GearKind.Neck] = 45, [GearKind.Wrist] = 45, [GearKind.Ring] = 45, [GearKind.Relic] = 105, [GearKind.Weapon] = 150,
        }, RunRewards.StartItemLevels);
        Assert.All(RunRewards.StartItemLevels, s => Assert.Equal(s.Value, GameGearData.FirstItemLevels[s.Key]));
        Assert.Equal(150, GameGearData.FirstLegendaryItemLevel);
    }

    [Theory]
    [InlineData(1, "Empyrean Sands", "Silken Hollow", "Wyrmheart")]
    [InlineData(7, "Empyrean Sands", "Sailor's Abyss", "Stormwatch", "Urrak Markets")]
    [InlineData(50, "Cithrel's Fall", "Ransack of Drakheim", "The Heart of Tuzari")]
    public void The_Dungeons_Of_An_Eternal_Difficulty_Are_LeagueDifficulties_Of_League5(int difficulty, params string[] dungeons) =>
        Assert.Equal(dungeons, GearItem.DungeonsOf("Rime").Where(new DungeonRun(League.Eternal, difficulty).Offers));

    [Fact]
    public void Every_Eternal_Difficulty_Has_A_Dungeon_And_Every_Dungeon_A_Difficulty()
    {
        Assert.All(RunRewards.Tables[League.Eternal].Difficulties, d => Assert.Contains(GearItem.DungeonsOf("Rime"), new DungeonRun(League.Eternal, d).Offers));
        Assert.All(GearItem.DungeonsOf("Rime"), d => Assert.NotEmpty(RunRewards.EternalDifficulties[d]));
    }

    [Fact]
    public void Every_Dungeon_Of_A_Hero_Has_A_Level_Type()
    {
        Assert.All(GearItem.DungeonsOf("Rime"), d => Assert.True(RunRewards.DungeonLevelTypes.ContainsKey(d)));
        Assert.Equal(["Cithrel's Fall", "Ransack of Drakheim", "The Heart of Tuzari"],
            GearItem.DungeonsOf("Rime").Where(d => RunRewards.DungeonLevelTypes[d] == LevelType.Dungeon));
    }
}
