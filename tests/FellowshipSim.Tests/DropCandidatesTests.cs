using FellowshipSim.Core.Customization;
using FellowshipSim.Core.Customization.StatEnchants;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Import;
using FellowshipSim.Engine.Ranking;

namespace FellowshipSim.Tests;

public class DropCandidatesTests
{
    private const int HeadLegendary = 5899;
    private const int ChestLegendary = 5898;

    public static TheoryData<string> Heroes => [.. GameGearData.Items.Keys];

    private static readonly IReadOnlyDictionary<Modifier, double> NoValues = new Dictionary<Modifier, double>();

    private static CharacterBuild Build(string hero) => RankingFixture.Profile(hero).Build;

    private static DropCandidates Drops(CharacterBuild build, int? tempers = null, int maxLegendaries = 1, IReadOnlyDictionary<Modifier, double>? values = null,
        params string[] dungeons) =>
        DropCandidates.For(build, DungeonRun.Default, dungeons.Length > 0 ? dungeons : GearItem.DungeonsOf(build.Hero), tempers, maxLegendaries, values ?? NoValues);

    private static IReadOnlyDictionary<Modifier, double> Values(string hero) =>
        BuildModifiers.Options(hero).Keys.OrderBy(m => m.Kind).ThenBy(m => m.Id).Index().ToDictionary(m => m.Item, m => m.Index + 1.0);

    private readonly record struct ItemInSlot(int ItemId, GearSlot Slot);

    private static CharacterBuild Without(CharacterBuild build, GearSlot slot)
    {
        var changed = build.Copy();
        changed.WearGear(build.Gear.Where(p => p.Slot != slot));
        return changed;
    }

    [Theory]
    [MemberData(nameof(Heroes))]
    public void Each_Item_Of_The_Dungeons_Is_A_Candidate_Once_In_Each_Slot_Of_Its_Kind_Other_Than_One_It_Is_Worn_In(string hero)
    {
        var build = Build(hero);
        var worn = build.Gear.Select(p => p.ItemId).ToHashSet();
        var expected = GearItem.Of(hero).Where(i => i.Dungeons.Length > 0 && !worn.Contains(i.Id)).SelectMany(i => GearSlots.Of(i.Kind).Select(s => new ItemInSlot(i.Id, s))).ToHashSet();
        var rows = Drops(build).Rows;
        Assert.Equal(expected.Count, rows.Count);
        Assert.Equal(expected, rows.Select(r => new ItemInSlot(r.Item.Id, r.Slot)).ToHashSet());
        Assert.Equal(Enumerable.Range(1, rows.Count), rows.Select(r => r.Id));
        Assert.All(rows, r => Assert.Equal(build.Gear.First(p => p.Slot == r.Slot).ItemId, r.Replaced!.Id));
        Assert.All(rows, r => Assert.Equal(GearSlots.All.Count, r.Change.Gear!.Select(p => p.Slot).Distinct().Count()));
    }

    [Theory]
    [MemberData(nameof(Heroes))]
    public void A_Ring_Or_Relic_Worn_Is_No_Candidate_For_The_Other_Slot(string hero)
    {
        var build = Build(hero);
        build.WearGear(build.Gear.Select(p => p with { Tempers = 0 }));
        foreach (var piece in build.Gear.Where(p => GearSlots.Kind(p.Slot) is GearKind.Ring or GearKind.Relic && GearItem.Find(hero, p.ItemId)!.Dungeons.Length > 0))
        {
            var row = Assert.Single(Drops(build).Rows, r => r.Item.Id == piece.ItemId);
            Assert.Equal(piece.Slot, row.Slot);
            Assert.Equal(8, row.Change.Gear!.Single(p => p.Slot == piece.Slot).Tempers);
        }
        Assert.All(Drops(build).Rows, r => Assert.Equal(r.Change.Gear!.Count, r.Change.Gear!.Select(p => p.ItemId).Distinct().Count()));
    }

    [Fact]
    public void An_Item_Worn_With_The_Drops_Tempers_Is_No_Candidate()
    {
        var build = Build("Rime");
        var ring = build.Gear.Single(p => p.Slot == GearSlot.Ring1);
        build.WearGear(build.Gear.Select(p => p == ring ? p with { Tempers = 4 } : p));
        Assert.DoesNotContain(Drops(build, tempers: 4).Rows, r => r.Item.Id == ring.ItemId);
        Assert.Contains(Drops(build, tempers: 5).Rows, r => r.Item.Id == ring.ItemId);
    }

    [Fact]
    public void An_Item_Of_Two_Picked_Dungeons_Is_One_Candidate()
    {
        var item = GearItem.Of("Rime").First(i => i is { Legendary: false, Kind: GearKind.Head, Dungeons.Length: 2 });
        Assert.Single(Drops(Build("Rime"), dungeons: item.Dungeons).Rows, r => r.Item.Id == item.Id);
    }

    [Theory]
    [MemberData(nameof(Heroes))]
    public void No_Candidate_Wears_More_Legendaries_Than_The_Limit_And_Each_Fits_Its_Capacity(string hero)
    {
        foreach (var most in new[] { 1, 2 })
        {
            foreach (var build in new[] { Build(hero), Without(Build(hero), GearSlot.Head), Without(Build(hero), GearSlot.Weapon) })
            {
                var drops = Drops(build, maxLegendaries: most, values: Values(hero));
                Assert.All(drops.Rows, r =>
                {
                    var changed = r.Change.ApplyTo(build);
                    Assert.InRange(changed.LegendariesWorn(), 0, most);
                    if (r.Slot == GearSlot.Weapon || new BuildModifiers(build).Fits(GearCapacity.Of(build)))
                    {
                        Assert.True(new BuildModifiers(changed).Fits(GearCapacity.Of(changed)), $"{r.Item.Name} in {r.Slot}");
                    }
                });
            }
        }
    }

    [Fact]
    public void A_Legendary_For_A_Regal_Piece_Removes_The_3_Modifiers_Of_The_Lowest_Value_And_The_Reverse_Adds_3_Of_The_Highest()
    {
        var build = Build("Rime");
        var head = build.Gear.Single(p => p.Slot == GearSlot.Head);
        Assert.Equal(HeadLegendary, head.ItemId);
        var values = Values("Rime");

        var regal = Drops(build, values: values).Rows.First(r => r.Slot == GearSlot.Head);
        var full = regal.Change.ApplyTo(build);
        Assert.All(regal.Change.Modifiers!, m => Assert.True(m.Count > 0));
        Assert.Equal(3, regal.Change.Modifiers!.Sum(m => m.Count));

        var row = Drops(full, values: values).Rows.Single(r => r.Item.Id == HeadLegendary);
        Assert.Equal(3, -row.Change.Modifiers!.Sum(m => m.Count));
        Assert.All(row.Change.Modifiers!, m => Assert.True(m.Count < 0));
        var changed = row.Change.ApplyTo(full);
        Assert.True(new BuildModifiers(changed).Fits(GearCapacity.Of(changed)));
        Assert.False(new BuildModifiers(new BuildChange(Gear: row.Change.Gear).ApplyTo(full)).Fits(GearCapacity.Of(changed)));
        Assert.Equal(new BuildModifiers(full).All().Keys.MinBy(m => values[m]), row.Change.Modifiers![0].Modifier);
    }

    [Fact]
    public void Modifiers_Already_Missing_Stay_Missing_When_A_Regal_Piece_Adds_Its_3()
    {
        var build = Build("Rime");
        build.StatEnchants.Clear();
        build.StatEnchantCounts.Clear();
        var row = Drops(build, values: Values("Rime")).Rows.First(r => r.Slot == GearSlot.Head);
        Assert.Equal(3, row.Change.Modifiers!.Sum(m => m.Count));
    }

    [Fact]
    public void A_Legendary_For_Another_Slot_Changes_The_Worn_Ones_Slot_To_The_Regal_Item_Of_The_Best_Ratings()
    {
        var build = Build("Rime");
        var values = StatEnchant.All.ToDictionary(e => new Modifier(ModifierKind.StatEnchant, e.Id),
            e => e.FirstRating == StatType.SpiritRating || e.SecondRating == StatType.SpiritRating ? 10.0 : 0);
        var row = Drops(build, values: values).Rows.Single(r => r.Item.Id == ChestLegendary);
        var head = GearItem.Find("Rime", row.Change.Gear!.Single(p => p.Slot == GearSlot.Head).ItemId)!;
        Assert.False(head.Legendary);
        Assert.Equal(GearItem.Of("Rime").Where(i => i.Kind == GearKind.Head && !i.Legendary).Max(i => i.StatsAt(8).Spirit), head.StatsAt(8).Spirit);
        Assert.Null(row.Change.Modifiers);
        Assert.Equal([GearSlot.Chest, GearSlot.Head], row.Change.ChangedPieces(build).Select(p => p.Slot));
    }

    [Fact]
    public void A_Legendary_With_No_Regal_Item_For_The_Worn_Ones_Slot_Is_Left_Out_With_That_Slot()
    {
        var drops = DropCandidates.Of(Build("Rime"), DungeonRun.Default, [.. GearItem.Of("Rime").Where(i => i.Legendary || i.Kind != GearKind.Head)], null, 1, NoValues);
        Assert.DoesNotContain(drops.Rows, r => r.Item.Legendary);
        Assert.Contains(new LeftOutDrop(GearItem.Find("Rime", ChestLegendary)!, GearSlot.Head), drops.LeftOut);
    }

    [Fact]
    public void Drop_Tempers_Of_4_Are_4_On_A_Regal_Drop_And_0_On_A_Legendary()
    {
        var rows = Drops(Without(Build("Rime"), GearSlot.Head), tempers: 4).Rows;
        Assert.All(rows, r => Assert.Equal(r.Item.Legendary ? 0 : 4, r.Change.Gear!.Single(p => p.Slot == r.Slot).Tempers));
        Assert.Contains(rows, r => r.Item.Legendary);
        Assert.All(Drops(Build("Rime"), tempers: 50).Rows.Where(r => !r.Item.Legendary), r => Assert.Equal(8, r.Change.Gear!.Single(p => p.Slot == r.Slot).Tempers));
    }

    [Fact]
    public void A_Relic_And_A_Weapon_Line_With_No_Tempers_Stay_Worn_In_Every_Candidate()
    {
        var text = new SimcProfile(Build("Rime"), "").Format();
        var lines = text.Split('\n').Select(l => l.StartsWith("relic") || l.StartsWith("weapon=") ? l.TrimEnd().Replace(",tempers=8", "") : l);
        var build = SimcProfile.Parse(string.Join('\n', lines)).Build;
        Assert.DoesNotContain(build.Gear, p => p.Slot is GearSlot.Relic1 or GearSlot.Weapon);
        var row = Drops(build).Rows.First(r => r.Slot == GearSlot.Feet);
        var changed = row.Change.ApplyTo(build);
        Assert.Equal(build.Relic1ItemId, changed.Relic1ItemId);
        Assert.Equal(build.Relic2ItemId, changed.Relic2ItemId);
        Assert.Equal(build.WeaponAbilityId, changed.WeaponAbilityId);
        Assert.Equal(GearSlots.All.Count, changed.Gear.Count);
    }

    [Fact]
    public void Each_Ratings_Value_Comes_From_The_Pairs_Of_The_Stat_Enchants()
    {
        double Value(StatType rating) => rating switch { StatType.CritRating => 1, StatType.ExpertiseRating => 2, StatType.HasteRating => 3, _ => 4 };
        var values = StatEnchant.All.ToDictionary(e => new Modifier(ModifierKind.StatEnchant, e.Id), e => 6 * (Value(e.FirstRating) + Value(e.SecondRating)));
        Assert.Equal(1 * 5 + 2 * 6 + 3 * 7 + 4 * 8, new RatingValues(values).Of(new GearStats(100, 100, 5, 6, 7, 8)), 9);
    }
}
