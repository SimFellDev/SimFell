using FellowshipSim.Core.Customization;
using FellowshipSim.Core.Import;
using FellowshipSim.Engine.Ranking;
using FellowshipSim.UI.Jobs;
using FellowshipSim.UI.Pages;

namespace FellowshipSim.Tests;

public class ExpectedGainsTests
{
    private const string Dungeon = "Cithrel's Fall";
    private const double BaseMean = 1000;

    private static readonly CharacterBuild Build = RankingFixture.Profile("Rime").Build;

    private static readonly IReadOnlyDictionary<Modifier, double> NoValues = new Dictionary<Modifier, double>();

    private static GearItem Drop(GearKind kind, bool legendary = false) =>
        GearItem.Of("Rime").First(i => i.Kind == kind && i.Legendary == legendary && i.Dungeons.Contains(Dungeon) && Build.Gear.All(p => p.ItemId != i.Id));

    private static DungeonGain Gain(DungeonRun run, IReadOnlyList<GearItem> items, Func<DropCandidate, double> gain, RankMeasure measure = RankMeasure.Dps, double margin = 1)
    {
        var candidates = DropCandidates.Of(Build, run, items, null, 2, NoValues);
        var rows = candidates.Rows.Select(c => new RankRow(c.Id, BaseMean + gain(c), margin, 100, 1)).ToList();
        return Assert.Single(ExpectedGains.Of(Build, run, [Dungeon], candidates, new RankResult(new RankRow(null, BaseMean, 0, 100, 1), rows, [], []), new RankFocus(measure)));
    }

    [Fact]
    public void Three_Items_At_Eternal_7_Have_The_Mean_Gain_By_Rarity_Weight_And_The_Chance_Of_4_Rolls()
    {
        var (better, worse, legendary) = (Drop(GearKind.Hands), Drop(GearKind.Feet), Drop(GearKind.Legs, legendary: true));
        var gain = Gain(DungeonRun.Default, [better, worse, legendary], c => c.Item == better ? 60 : c.Item == worse ? -20 : 100);
        Assert.Equal(Dungeon, gain.Name);
        Assert.Equal(new GearRolls(2, 2), gain.Rolls);
        Assert.Equal(0.97 * (60 + 0) / 2 + 0.03 * 100, gain.ExpectedGain, 9);
        Assert.Equal(32.1, gain.ExpectedGain, 9);
        Assert.Equal(0.944669, gain.Chance, 6);
    }

    [Fact]
    public void Low_And_High_Rolls_At_Eternal_5_Have_Their_Own_Item_Level_And_Chance()
    {
        var (item, other) = (Drop(GearKind.Hands), Drop(GearKind.Feet));
        var gains = new Dictionary<ItemDrop, double>
        {
            [new(item.Id, GearRarity.Epic, 240)] = 0.5,
            [new(item.Id, GearRarity.Regal, 240)] = 10,
            [new(item.Id, GearRarity.Epic, 255)] = 20,
            [new(item.Id, GearRarity.Regal, 255)] = 40,
        };
        var gain = Gain(new DungeonRun(League.Eternal, 5), [item, other], c => gains.GetValueOrDefault(c.Drop, -5));
        Assert.Equal((2 * 1.25 + 2 * 12.5) / 4, gain.ExpectedGain, 9);
        Assert.Equal(1 - 0.875 * 0.875 * 0.5 * 0.5, gain.Chance, 9);
    }

    [Fact]
    public void Extra_Low_Rolls_Weigh_More_In_The_Mean_And_Add_To_The_Chance()
    {
        var (item, other) = (Drop(GearKind.Hands), Drop(GearKind.Feet));
        var gain = Gain(new DungeonRun(League.Eternal, 50), [item, other], c => c.Item == item ? 10 : -10);
        Assert.Equal(new GearRolls(6, 2), gain.Rolls);
        Assert.Equal(0.97 * 5, gain.ExpectedGain, 9);
        Assert.Equal(1 - Math.Pow(1 - 0.97 / 2, 8), gain.Chance, 9);
    }

    [Fact]
    public void A_Ring_Counts_Once_With_Its_Better_Slot()
    {
        var (ring, other) = (Drop(GearKind.Ring), Drop(GearKind.Feet));
        var gain = Gain(DungeonRun.Default, [ring, other], c => c.Slot == GearSlot.Ring1 ? 30 : c.Slot == GearSlot.Ring2 ? 50 : -5);
        Assert.Equal(0.97 * 50 / 2, gain.ExpectedGain, 9);
    }

    [Fact]
    public void An_Item_Worn_With_No_Candidate_Counts_As_No_Gain()
    {
        var worn = Build.Gear.Select(p => GearItem.Find("Rime", p.ItemId)!).First(i => !i.Legendary && i.Dungeons.Contains(Dungeon));
        var item = Drop(GearKind.Hands);
        Assert.Equal(0.97 * 40 / 2, Gain(DungeonRun.Default, [worn, item], _ => 40).ExpectedGain, 9);
    }

    [Fact]
    public void A_Gain_Within_Its_Margin_Counts_As_None()
    {
        var gain = Gain(DungeonRun.Default, [Drop(GearKind.Hands)], _ => 5, margin: 6);
        Assert.Equal(0, gain.ExpectedGain);
        Assert.Equal(0, gain.Chance);
    }

    [Fact]
    public void Lower_Ehrps_Is_The_Gain_Of_A_Tank()
    {
        var (lower, higher) = (Drop(GearKind.Hands), Drop(GearKind.Feet));
        Assert.Equal(0.97 * 60 / 2, Gain(DungeonRun.Default, [lower, higher], c => c.Item == lower ? -60 : 20, RankMeasure.Ehrps).ExpectedGain, 9);
    }

    [Fact]
    public void Each_Item_At_Eternal_5_Is_A_Candidate_At_Both_Rarities_And_Both_Item_Levels()
    {
        var item = Drop(GearKind.Hands);
        var rows = DropCandidates.Of(Build, new DungeonRun(League.Eternal, 5), [item], null, 1, NoValues).Rows;
        Assert.Equal(
        [
            new(item.Id, GearRarity.Epic, 240), new(item.Id, GearRarity.Regal, 240), new(item.Id, GearRarity.Epic, 255), new ItemDrop(item.Id, GearRarity.Regal, 255),
        ], rows.Select(r => r.Drop));
        Assert.All(rows, r => Assert.Equal(r.Drop.In(GearSlot.Hands, r.Drop.ItemLevel == 240 ? 3 : 4), r.Change.Gear!.Single(p => p.Slot == GearSlot.Hands)));
        Assert.Equal(2, DropCandidates.Of(Build, new DungeonRun(League.Eternal, 5), [item], 2, 1, NoValues).Rows[0].Change.Gear!.Single(p => p.Slot == GearSlot.Hands).Tempers);
    }

    [Fact]
    public void Item_Types_Drop_From_Their_Start_Item_Level_And_Legendaries_From_Eternal_7()
    {
        IReadOnlySet<GearKind> Kinds(int difficulty) => DropCandidates.For(Build, new DungeonRun(League.Eternal, difficulty), [Dungeon], null, 1, NoValues).Rows
            .Select(r => r.Item.Kind).ToHashSet();
        Assert.Contains(GearKind.Ring, Kinds(1));
        Assert.DoesNotContain(GearKind.Relic, Kinds(1));
        Assert.Contains(GearKind.Relic, Kinds(2));
        Assert.DoesNotContain(GearKind.Weapon, Kinds(2));
        Assert.Contains(GearKind.Weapon, Kinds(3));
        Assert.All(DropCandidates.For(Build, new DungeonRun(League.Eternal, 3), [Dungeon], null, 1, NoValues).Rows.Where(r => r.Item.Kind == GearKind.Weapon),
            r => Assert.Equal(150, r.Drop.ItemLevel));
        Assert.DoesNotContain(DropCandidates.For(Build, new DungeonRun(League.Eternal, 6), [Dungeon], null, 1, NoValues).Rows, r => r.Item.Legendary);
    }

    [Fact]
    public void Every_Difficulty_From_Eternal_7_Has_The_Rows_Of_The_Top_Drops()
    {
        var rows = DropCandidates.For(Build, DungeonRun.Default, [Dungeon], null, 1, NoValues).Rows;
        Assert.All(rows, r => Assert.True(r.Item.IsTopDrop(r.Drop.ItemLevel, r.Drop.Rarity)));
        foreach (var difficulty in new[] { 8, 21, 50 })
        {
            var others = DropCandidates.For(Build, new DungeonRun(League.Eternal, difficulty), [Dungeon], null, 1, NoValues).Rows;
            Assert.Equal(rows.Select(r => r.Drop), others.Select(r => r.Drop));
            Assert.Equal(rows.Select(r => r.Change.Gear!.ToHashSet()), others.Select(r => r.Change.Gear!.ToHashSet()));
        }
    }

    [Fact]
    public void A_Pinnacle_Run_Drops_From_Every_Dungeon_And_Is_One_Row()
    {
        var run = new DungeonRun(League.Pinnacle, 27);
        var candidates = DropCandidates.For(Build, run, [], null, 1, NoValues);
        Assert.Equal(DropCandidates.For(Build, DungeonRun.Default, GearItem.DungeonsOf("Rime"), null, 1, NoValues).Rows.Select(r => r.Drop), candidates.Rows.Select(r => r.Drop));
        var gain = Gain(run, [Drop(GearKind.Hands), Drop(GearKind.Legs, legendary: true)], _ => 10);
        Assert.Equal("Pinnacle 27", gain.Name);
        Assert.Equal(new GearRolls(5, 2), gain.Rolls);
        Assert.Equal(10, gain.ExpectedGain, 9);
        Assert.Equal(1, gain.Chance, 9);
    }

    [Fact]
    public void A_Casual_Run_Drops_For_The_Slot_Of_The_Lowest_Item_Level_At_The_Rarity_Picked()
    {
        var build = Build.Copy();
        build.WearGear(Build.Gear.Select(p => p.Slot == GearSlot.Ring2 ? p with { ItemLevel = 240, Rarity = GearRarity.Rare, Tempers = 0 } : p));
        var run = new DungeonRun(League.Casual, 1, GearRarity.Epic);
        var rows = DropCandidates.For(build, run, [], null, 1, NoValues).Rows;
        Assert.Equal([GearKind.Ring], rows.Select(r => r.Item.Kind).Distinct());
        Assert.Equal([255, 270], rows.Select(r => r.Drop.ItemLevel).Distinct().Order());
        Assert.All(rows, r => Assert.Equal(GearRarity.Epic, r.Drop.Rarity));
        Assert.Equal("Casual Beginner", run.Title);
        Assert.Equal([300], DropCandidates.For(Build, run, [], null, 1, NoValues).Rows.Select(r => r.Drop.ItemLevel).Distinct());
    }

    [Fact]
    public void Dungeons_Sort_By_Expected_Gain_And_One_With_No_Row_Stays()
    {
        var drops = new RunGains(DungeonRun.Default, [new("A", new(1, 1), 1, 0.2), new("B", new(2, 2), 3, 0.1), new("C", new(1, 1), 0, 0)]);
        var groups = RankingGroups.By(RankingGrouping.Dungeon, [], drops);
        Assert.Equal(["B", "A", "C"], groups.Select(g => g.Title));
        Assert.Equal(drops.Dungeons[1], groups[0].Gain);
        Assert.Empty(RankingGroups.By(RankingGrouping.Slot, [], drops));
    }

    [Fact]
    public void Offered_Dungeons_Sort_First_Then_By_Expected_Gain()
    {
        var drops = new RunGains(DungeonRun.Default, [new("A", new(1, 1), 9, 0.2, Offered: false), new("B", new(2, 2), 3, 0.1), new("C", new(1, 1), 5, 0), new("D", new(1, 1), 12, 0, Offered: false)]);
        Assert.Equal(["C", "B", "D", "A"], RankingGroups.By(RankingGrouping.Dungeon, [], drops).Select(g => g.Title));
        Assert.False(Gain(DungeonRun.Default, [Drop(GearKind.Hands)], _ => 5).Offered);
        Assert.True(Gain(new DungeonRun(League.Eternal, 10), [Drop(GearKind.Hands)], _ => 5).Offered);
        Assert.True(Gain(new DungeonRun(League.Pinnacle, 14), [Drop(GearKind.Hands)], _ => 5).Offered);
    }

    [Fact]
    public void The_Page_Picks_The_Offered_Dungeons_Again_After_A_Change_Of_Difficulty_League_Or_Hero()
    {
        string[] seven = ["Empyrean Sands", "Sailor's Abyss", "Stormwatch", "Urrak Markets"];
        var state = new SimPageState();
        Assert.Equal(seven, state.PickedDungeons);
        Assert.Equal(13, state.DropDungeons.Count);
        state.LeftOutDungeons.Clear();
        state.DropRun = state.DropRun with { Difficulty = 50 };
        Assert.Equal(["Cithrel's Fall", "Ransack of Drakheim", "The Heart of Tuzari"], state.PickedDungeons);
        state.DropRun = new DungeonRun(League.Pinnacle, 14);
        state.DropRun = DungeonRun.Default;
        Assert.Equal(seven, state.PickedDungeons);
        state.LeftOutDungeons.Clear();
        state.DropRun = state.DropRun with { CasualRarity = GearRarity.Rare };
        Assert.Equal(13, state.PickedDungeons.Count);
        state.UseBuild(RankingFixture.Profile("Rime").Build);
        Assert.Equal(13, state.PickedDungeons.Count);
        state.UseBuild(RankingFixture.Profile("Mara").Build);
        Assert.Equal(seven, state.PickedDungeons);
    }
}
