using System.Text.Json.Nodes;
using FellowshipSim.Core.APL;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Import;
using FellowshipSim.Engine;
using FellowshipSim.Engine.Replay;
using FellowshipSim.UI.Build;
using FellowshipSim.UI.Pages;
using FellowshipSim.UI.Services;

namespace FellowshipSim.Tests;

public sealed class BagTests : IDisposable
{
    private readonly string _data = Path.Combine(Path.GetTempPath(), $"simfell-bags-{Guid.NewGuid():N}");

    private static string ProfilePath(string hero) =>
        Path.Combine(TestPaths.RepositoryRoot, "profiles", "winter-reset", $"winter-reset_{hero.ToLowerInvariant()}.simc");

    private static CharacterBuild WinterReset(string hero = "Rime") => SimcProfile.Load(ProfilePath(hero)).Build;

    private static string Text(CharacterBuild build) => new SimcProfile(build, "").Format();

    private static CharacterBuild WithAnItemOfEachKind(CharacterBuild build)
    {
        foreach (var kind in Enum.GetValues<GearKind>().Reverse())
        {
            var item = GearItem.Of(build.Hero).First(i => i.Kind == kind && !i.Legendary);
            build.AddToBag(new BagItem(item.Id, 3));
        }
        return build;
    }

    public static TheoryData<string> Heroes => [.. Core.Catalog.Heroes.Keys];

    [Theory]
    [MemberData(nameof(Heroes))]
    public async Task A_Bag_With_An_Item_Of_Each_Slot_Kind_Is_The_Same_After_A_Save(string hero)
    {
        var build = WithAnItemOfEachKind(WinterReset(hero));
        var text = Text(build);
        var read = SimcProfile.Parse(text).Build;
        Assert.Equal(build.Bag.OrderBy(b => b.ItemId), read.Bag.OrderBy(b => b.ItemId));
        Assert.Equal(Enum.GetValues<GearKind>(), read.Bag.Select(b => GearItem.Find(hero, b.ItemId)!.Kind));
        Assert.Equal(text, Text(read));

        var profiles = new ProfileStore(new DiskBlobStore(_data));
        var entry = new ProfileEntry(hero, "bag");
        await profiles.SaveAsync(Visitor.DataFolderOwner, entry, text);
        var saved = SimcProfile.Parse((await profiles.ReadAsync(Visitor.DataFolderOwner, entry))!).Build;
        Assert.Equal(read.Bag, saved.Bag);
        Assert.Empty(SimProfile.Problems(text));
    }

    [Fact]
    public void Bag_Lines_Are_After_The_Gear_By_Slot_Kind_And_Then_Name()
    {
        var build = SimcProfile.Parse("rime=\"x\"\nbag=ashas_chronoshift_spire,id=5984,tempers=8\nbag=frostweave_helm,id=5899\nbag=bonebleached_headwrap,id=5885,tempers=6\nhead=bonebleached_headwrap,id=5885,tempers=8\ncrit_rating=300\n"
            .Replace("frostweave_helm", AplNames.Slug(GearItem.Find("Rime", 5899)!.Name))).Build;
        var lines = Text(build).ReplaceLineEndings("\n").TrimEnd('\n').Split('\n');
        var names = new[] { 5885, 5899 }.Select(id => GearItem.Find("Rime", id)!.Name).Order(StringComparer.Ordinal).Select(AplNames.Slug).ToList();
        Assert.StartsWith("head=", lines[^5]);
        Assert.StartsWith($"bag={names[0]},", lines[^4]);
        Assert.StartsWith($"bag={names[1]},", lines[^3]);
        Assert.Equal("bag=ashas_chronoshift_spire,id=5984,tempers=8", lines[^2]);
        Assert.Equal("crit_rating=300", lines[^1]);
    }

    [Theory]
    [InlineData("bag=bonebleached_headwrap", "a bag line is <item>,id=<item id>,tempers=<count>")]
    [InlineData("bag=bonebleached_headwrap,id=1", "Rime has no item 1")]
    [InlineData("bag=icicled_circlet,id=5885", "item 5885 is bonebleached_headwrap")]
    [InlineData("bag=bonebleached_headwrap,id=5885,tempers=9", "bonebleached_headwrap takes 0 to 8 tempers")]
    public void A_Bag_Line_Has_The_Checks_Of_A_Gear_Line(string line, string problem)
    {
        Assert.Contains(problem, Assert.ThrowsAny<FormatException>(() => SimcProfile.Parse($"rime=\"x\"\n{line}\n")).Message);
    }

    [Fact]
    public void A_Second_Bag_Line_Of_One_Item_Replaces_The_First()
    {
        var build = SimcProfile.Parse("rime=\"x\"\nbag=bonebleached_headwrap,id=5885,tempers=2\nbag=bonebleached_headwrap,id=5885,tempers=6\n").Build;
        Assert.Equal([new BagItem(5885, 6)], build.Bag);
    }

    [Fact]
    public void A_Bag_Line_Changes_No_Stat_And_No_Gear()
    {
        const string stats = "rime=\"x\"\nprimary_stat=500\ncrit_rating=300\n";
        var build = SimcProfile.Parse($"{stats}bag=bonebleached_headwrap,id=5885,tempers=8\nbag=ashas_chronoshift_spire,id=5984,tempers=8\n").Build;
        Assert.Empty(build.Gear);
        Assert.Equal(0, build.WeaponAbilityId);
        build.Bag.Clear();
        Assert.Equal(Text(SimcProfile.Parse(stats).Build), Text(build));
    }

    [Fact]
    public void A_Sim_With_Bag_Lines_Has_The_Result_Without_Them()
    {
        var plain = WinterReset();
        var bagged = WithAnItemOfEachKind(plain.Copy());
        var list = DefaultActionLists.Read("Rime", DefaultActionLists.DefaultName)!;
        var settings = new SimSettings(4, 60, 2, 7, DegreeOfParallelism: 1);
        string Job(CharacterBuild build) => new SimProfile(new SimcProfile(build, list), settings).Format();
        Assert.Contains("bag=", Job(bagged));

        IReadOnlyList<double> Damage(string profile) => new MonteCarloSimulator(SimProfile.Parse(profile).Profile.Build, AplParser.ParseScript(list))
            .Run(SimTime.FromSeconds(60), 4, 2, seeds: FightSeeds.Of(7), degreeOfParallelism: 1, keepFightDamage: true).IterationDamage!;
        Assert.Equal(Damage(Job(plain)), Damage(Job(bagged)));
    }

    [Theory]
    [MemberData(nameof(Heroes))]
    public void A_Build_Without_A_Bag_Has_No_Bag_Line(string hero)
    {
        Assert.Empty(WinterReset(hero).Bag);
        Assert.DoesNotContain("bag=", Text(WinterReset(hero)));
    }

    [Fact]
    public void The_Bag_Takes_Items_Tempers_And_The_Gear_Worn()
    {
        var editor = new BuildEditor(WinterReset());
        var stats = editor.Build.GearTotals();
        editor.AddToBag(5885, 3);
        editor.AddToBag(5899, 8);
        editor.AddToBag(1, 8);
        Assert.Equal([new BagItem(5885, 3), new BagItem(5899, 0)], editor.Build.Bag);

        editor.SetBagTempers(5885, 20);
        editor.SetBagTempers(5984, 4);
        Assert.Equal(new BagItem(5885, 8), editor.InBag(5885));
        Assert.Null(editor.InBag(5984));

        editor.RemoveFromBag(5885);
        Assert.Equal([new BagItem(5899, 0)], editor.Build.Bag);
        editor.ClearBag();
        editor.AddWornToBag();
        Assert.Equal(editor.Build.Gear.Select(p => new BagItem(p.ItemId, p.Tempers)).ToHashSet(), editor.Build.Bag.ToHashSet());
        Assert.All(editor.Build.Bag, b => Assert.True(editor.IsWorn(b.ItemId)));
        Assert.Equal(stats, editor.Build.GearTotals());
        editor.ClearBag();
        Assert.Empty(editor.Build.Bag);
    }

    [Fact]
    public void An_Item_The_Hero_Does_Not_Have_Leaves_The_Bag_And_Is_Named()
    {
        var build = WinterReset();
        build.Bag.AddRange([new BagItem(5885, 8), new BagItem(999_999, 8)]);
        Assert.Equal(["bag item 999999"], BuildEditor.RemoveUnknown(build));
        Assert.Equal([new BagItem(5885, 8)], build.Bag);
    }

    [Fact]
    public void A_Log_Adds_Its_Items_To_The_Builds_Bag_With_The_Logs_Tempers()
    {
        var logged = WinterReset();
        var worn = logged.Gear.First(p => p.Slot == GearSlot.Chest || p.Slot == GearSlot.Ring1);
        var other = GearItem.Of("Rime").First(i => logged.Gear.All(p => p.ItemId != i.Id) && i.MaxTempers > 0);
        List<BagItem> bag = [new(other.Id, 2), new(worn.ItemId, 1)];

        BuildEditor.FillBagFromLog(logged, bag);

        Assert.Contains(new BagItem(other.Id, 2), logged.Bag);
        Assert.Contains(new BagItem(worn.ItemId, worn.Tempers), logged.Bag);
        Assert.Equal(logged.Gear.Select(p => p.ItemId).Append(other.Id).Order(), logged.Bag.Select(b => b.ItemId).Order());
        Assert.Equal([new BagItem(other.Id, 2), new BagItem(worn.ItemId, 1)], bag);
    }

    [Fact]
    public void The_Bag_Of_A_New_Build_From_A_Log_Has_The_Logs_Items()
    {
        const string combatant = """{ "gear": [{ "id": 5885, "quality": 5, "upgrades": 6 }, { "id": 5898, "quality": 6, "upgrades": 0 }, { "id": 5984, "quality": 5, "upgrades": 8 }] }""";
        var logged = CharacterReader.FromCombatantInfo(JsonNode.Parse(combatant)!.AsObject(), "player", "Rime");
        Assert.Empty(logged.Bag);
        BuildEditor.FillBagFromLog(logged, []);
        Assert.Equal([new BagItem(5885, 6), new BagItem(5898, 0), new BagItem(5984, 8)], logged.Bag);
    }

    [Fact]
    public void A_Change_Of_The_Bag_Is_An_Edit_And_Discard_Takes_It_Back()
    {
        var state = new SimPageState();
        state.UseBuild(WithAnItemOfEachKind(WinterReset()));
        Assert.False(state.HasBuildEdits);
        var item = state.Build.Bag[0];
        state.Editor.SetBagTempers(item.ItemId, 5);
        Assert.True(state.HasBuildEdits);
        state.DiscardBuildEdits();
        Assert.False(state.HasBuildEdits);
        Assert.Contains(item, state.Build.Bag);
        state.Editor.RemoveFromBag(item.ItemId);
        Assert.True(state.HasBuildEdits);
    }

    [Fact]
    public void A_Share_Link_Has_The_Worn_Gear_And_No_Bag()
    {
        var plain = WinterReset();
        var link = BuildShareLink.Create("https://simfelldev.github.io/", WithAnItemOfEachKind(plain.Copy()));
        Assert.Equal(BuildShareLink.Create("https://simfelldev.github.io/", plain), link);
        Assert.Empty(BuildShareLink.TryRead(link)!.Bag);
    }

    public void Dispose()
    {
        if (Directory.Exists(_data)) Directory.Delete(_data, recursive: true);
    }
}
