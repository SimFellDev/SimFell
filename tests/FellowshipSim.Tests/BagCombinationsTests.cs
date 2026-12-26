using FellowshipSim.Core;
using FellowshipSim.Core.APL;
using FellowshipSim.Core.Customization;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Import;
using FellowshipSim.Engine;
using FellowshipSim.Engine.Ranking;

namespace FellowshipSim.Tests;

public class BagCombinationsTests
{
    private readonly record struct Enumerated(string Totals, int Changed);

    private readonly record struct SameTotals(int Count, int Changed);

    private static readonly HashSet<int> NoneLeftOut = [];
    private static readonly HashSet<GearSlot> NoneLocked = [];

    public static TheoryData<string> Heroes => [.. Catalog.Heroes.Keys];

    private static CharacterBuild WinterReset(string hero = "Rime") =>
        SimcProfile.Load(Path.Combine(TestPaths.RepositoryRoot, "profiles", "winter-reset", $"winter-reset_{hero.ToLowerInvariant()}.simc")).Build;

    private static GearItem Item(string hero, GearPiece piece) => GearItem.Find(hero, piece.ItemId)!;

    private static CharacterBuild WithRandomBag(Random random, CharacterBuild build, Func<GearKind, int> count, bool randomTempers = false)
    {
        build.Bag.Clear();
        foreach (var kind in Enum.GetValues<GearKind>())
        {
            var items = GearItem.Of(build.Hero).Where(i => i.Kind == kind).ToArray();
            random.Shuffle(items);
            foreach (var item in items.Take(count(kind))) build.AddToBag(new BagItem(item.Id, randomTempers ? random.Next(item.MaxTempers + 1) : item.MaxTempers));
        }
        return build;
    }

    private static BagSelection RandomSelection(int seed)
    {
        var random = new Random(seed);
        var hero = Catalog.Heroes.Keys.Order().ElementAt(random.Next(Catalog.Heroes.Count));
        var build = WithRandomBag(random, WinterReset(hero), _ => random.Next(3), randomTempers: seed % 5 == 0);
        foreach (var item in GearItem.Of(hero).Where(i => i.Legendary && random.Next(2) == 0)) build.AddToBag(new BagItem(item.Id, 0));
        if (random.Next(3) == 0) build.WearGear(build.Gear.Where(_ => random.Next(6) > 0).ToList());
        var leftOut = build.Bag.Select(b => b.ItemId).Concat(build.Gear.Select(p => p.ItemId)).Where(_ => random.Next(8) == 0).ToHashSet();
        var locked = GearSlots.All.Where(_ => random.Next(6) == 0).ToHashSet();
        return BagSelection.For(build, leftOut, locked, random.Next(1, 4));
    }

    private static IEnumerable<IReadOnlyList<GearPiece>> Enumerate(BagSelection selection)
    {
        var slots = selection.Options.Keys.Order().ToList();
        var worn = new List<GearPiece>();

        bool Different(GearSlot slot, GearPiece piece)
        {
            if (worn.FirstOrDefault(w => GearSlots.Kind(w.Slot) == GearSlots.Kind(slot)) is not { } first) return true;
            if (first.ItemId == piece.ItemId) return false;
            var otherWayRound = selection.Options[first.Slot].Any(p => p.ItemId == piece.ItemId) && selection.Options[slot].Any(p => p.ItemId == first.ItemId);
            return !otherWayRound || first.ItemId < piece.ItemId;
        }

        IEnumerable<IReadOnlyList<GearPiece>> From(int at)
        {
            if (at == slots.Count)
            {
                if (worn.Count(p => Item(selection.Hero, p).Legendary) <= selection.MaxLegendaries) yield return worn;
                yield break;
            }
            foreach (var piece in selection.Options[slots[at]].Where(p => Different(slots[at], p)))
            {
                worn.Add(piece);
                foreach (var all in From(at + 1)) yield return all;
                worn.RemoveAt(worn.Count - 1);
            }
        }
        return From(0);
    }

    private static string Totals(string hero, IReadOnlyList<GearPiece> gear, bool armor)
    {
        var items = gear.Select(p => Item(hero, p)).ToList();
        var stats = gear.Aggregate(new GearStats(), (sum, p) => sum + Item(hero, p).StatsAt(p.Tempers));
        var relics = items.Where(i => i.Kind == GearKind.Relic).Select(i => i.Id).Order();
        var legendaries = items.Where(i => i.Legendary).Select(i => i.Id).Order();
        return $"{stats} {items.Sum(i => i.WeaponAbilityId)} {string.Join('+', relics)} {string.Join('+', legendaries)} {(armor ? items.Sum(i => i.Armor) : 0)}";
    }

    [Fact]
    public void The_Count_Of_50_Random_Bags_Equals_A_Direct_Enumeration_And_The_Sum_Of_The_Candidates()
    {
        for (var seed = 1; seed <= 50; seed++)
        {
            var selection = RandomSelection(seed);
            var count = BagCombinations.Count(selection);
            Assert.True(count == Enumerate(selection).LongCount(), $"seed {seed}: {count}");
            Assert.Equal(count, BagCombinations.Distinct(selection, armorCounts: seed % 2 == 0).Sum(c => (long)c.Combinations));
        }
    }

    [Theory]
    [InlineData("Rime", false)]
    [InlineData("Helena", true)]
    [InlineData("Vigour", true)]
    public void Every_Combination_Of_A_Small_Bag_Has_One_Candidate_With_Its_Totals_And_The_Fewest_Changed_Pieces(string hero, bool armorCounts)
    {
        var random = new Random(5);
        var build = WithRandomBag(random, WinterReset(hero), kind => kind is GearKind.Back or GearKind.Hands or GearKind.Feet or GearKind.Wrist or GearKind.Neck ? 2 : 1);
        foreach (var item in GearItem.Of(hero).Where(i => i.Legendary)) build.AddToBag(new BagItem(item.Id, 0));
        var selection = BagSelection.For(build, NoneLeftOut, NoneLocked, 1);
        int Changed(IEnumerable<GearPiece> gear) => gear.Count(p => build.Gear.All(w => w.Slot != p.Slot || w.ItemId != p.ItemId));

        var expected = Enumerate(selection).Select(gear => new Enumerated(Totals(hero, gear, armorCounts), FewestChanged(gear)))
            .GroupBy(c => c.Totals).ToDictionary(g => g.Key, g => new SameTotals(g.Count(), g.Min(c => c.Changed)));
        int FewestChanged(IReadOnlyList<GearPiece> gear) => gear.GroupBy(p => GearSlots.Kind(p.Slot)).Sum(kind =>
            kind.Count() - kind.Count(p => build.Gear.Any(w => w.ItemId == p.ItemId)));

        var candidates = BagCombinations.Distinct(selection, armorCounts);
        Assert.Equal(expected.Count, candidates.Count);
        Assert.InRange(candidates.Count, 1000, BagCombinations.Count(selection) - 1);
        var keys = new CombinationKeys(selection, armorCounts);
        Assert.Equal(candidates.Count, candidates.Select(keys.Of).Distinct().Count());
        Assert.All(candidates, c =>
        {
            var gear = c.Pieces(selection);
            var same = expected[Totals(hero, gear, armorCounts)];
            Assert.Equal(same.Count, c.Combinations);
            Assert.Equal(same.Changed, Changed(gear));
            Assert.Equal(14, gear.Select(p => p.Slot).Distinct().Count());
        });
        Assert.Single(candidates, c => Changed(c.Pieces(selection)) == 0);
    }

    [Theory]
    [MemberData(nameof(Heroes))]
    public async Task Two_Combinations_With_One_Key_Have_One_Sim_Result_For_One_Seed(string hero)
    {
        var build = WithRandomBag(new Random(3), WinterReset(hero), kind => kind switch
        {
            GearKind.Feet or GearKind.Wrist => 3,
            GearKind.Shoulders or GearKind.Back or GearKind.Hands or GearKind.Neck or GearKind.Ring => 2,
            _ => 0,
        });
        var selection = BagSelection.For(build, NoneLeftOut, NoneLocked, 1);
        var armorCounts = GameHeroData.ByName(hero)!.Role != Role.Dps;
        var totals = Totals(hero, BagCombinations.Distinct(selection, armorCounts).MaxBy(c => c.Combinations).Pieces(selection), armorCounts);
        var same = Enumerate(selection).Where(gear => Totals(hero, gear, armorCounts) == totals).Take(2).Select(g => g.ToList()).ToList();
        Assert.Equal(2, same.Count);
        Assert.NotEqual(same[0], same[1]);

        var list = DefaultActionLists.Read(hero, DefaultActionLists.DefaultName)!;
        var settings = new SimSettings(3, 60, FirstSeed: 7, DegreeOfParallelism: 1);
        async Task<string> Sim(IReadOnlyList<GearPiece> gear) => System.Text.Json.JsonSerializer.Serialize(
            await new LocalSimEngine().SimulateAsync(new SimcProfile(new BuildChange(Gear: gear).ApplyTo(build), list), settings), SimChunks.Json);
        Assert.Equal(await Sim(same[0]), await Sim(same[1]));
    }

    [Fact]
    public void A_Slot_Has_The_Item_Worn_And_The_Bags_Items_Of_Its_Kind_With_The_Higher_Tempers()
    {
        var build = WinterReset();
        var back = build.Gear.Single(p => p.Slot == GearSlot.Back);
        build.WearGear(build.Gear.Select(p => p.Slot == GearSlot.Back ? p with { Tempers = 3 } : p));
        build.AddToBag(new BagItem(back.ItemId, 5));
        build.AddToBag(new BagItem(5803, 2));
        build.AddToBag(new BagItem(999_999, 2));

        var open = BagSelection.For(build, NoneLeftOut, NoneLocked, 1);
        Assert.Equal([new GearPiece(GearSlot.Back, back.ItemId, 5), new GearPiece(GearSlot.Back, 5803, 2)], open.Options[GearSlot.Back]);
        Assert.Equal(GearSlots.All, open.Options.Keys.Order());
        Assert.Equal(2, BagCombinations.Count(open));

        var locked = BagSelection.For(build, NoneLeftOut, new HashSet<GearSlot> { GearSlot.Back }, 1);
        Assert.Equal([new GearPiece(GearSlot.Back, back.ItemId, 3)], locked.Options[GearSlot.Back]);

        var without = BagSelection.For(build, new HashSet<int> { back.ItemId }, NoneLocked, 1);
        Assert.Equal([new GearPiece(GearSlot.Back, 5803, 2)], without.Options[GearSlot.Back]);
        var nothing = BagSelection.For(build, new HashSet<int> { back.ItemId, 5803 }, NoneLocked, 1);
        Assert.Equal([new GearPiece(GearSlot.Back, back.ItemId, 3)], nothing.Options[GearSlot.Back]);
    }

    [Fact]
    public void A_Pair_Of_Rings_Is_One_Combination_And_A_Locked_Ring_Is_In_Each_Pair()
    {
        var build = WinterReset();
        var worn = build.Gear.Single(p => p.Slot == GearSlot.Ring1).ItemId;
        foreach (var ring in GearItem.Of("Rime").Where(i => i.Kind == GearKind.Ring && build.Gear.All(p => p.ItemId != i.Id)).Take(3)) build.AddToBag(new BagItem(ring.Id, 8));
        build.AddToBag(new BagItem(worn, 8));
        Assert.Equal(10, BagCombinations.Count(BagSelection.For(build, NoneLeftOut, NoneLocked, 1)));

        var locked = BagSelection.For(build, NoneLeftOut, new HashSet<GearSlot> { GearSlot.Ring1 }, 1);
        Assert.Equal(4, BagCombinations.Count(locked));
        Assert.All(BagCombinations.Distinct(locked, false), c => Assert.Equal(worn, c.Pieces(locked).Single(p => p.Slot == GearSlot.Ring1).ItemId));
    }

    [Fact]
    public void A_Slot_With_No_Option_Stays_As_It_Is()
    {
        var build = WinterReset();
        build.WearGear(build.Gear.Where(p => p.Slot is not (GearSlot.Ring1 or GearSlot.Ring2 or GearSlot.Neck)).ToList());
        Assert.Equal(1, BagCombinations.Count(BagSelection.For(build, NoneLeftOut, NoneLocked, 1)));

        build.AddToBag(new BagItem(5930, 8));
        var oneRing = BagSelection.For(build, NoneLeftOut, NoneLocked, 1);
        var candidate = Assert.Single(BagCombinations.Distinct(oneRing, false));
        Assert.Equal([new GearPiece(GearSlot.Ring1, 5930, 8)], candidate.Pieces(oneRing).Where(p => GearSlots.Kind(p.Slot) == GearKind.Ring));
        Assert.DoesNotContain(candidate.Pieces(oneRing), p => p.Slot == GearSlot.Neck);
    }

    [Fact]
    public void A_Change_From_A_Legendary_To_A_Regal_Piece_Adds_Modifiers_And_The_Reverse_Removes_Them()
    {
        var build = WinterReset();
        build.AddToBag(new BagItem(5885, 8));
        var selection = BagSelection.For(build, NoneLeftOut, NoneLocked, 1);
        var values = BuildModifiers.Options("Rime").Keys.ToDictionary(m => m, m => 1.0 + m.Id % 7);
        var candidates = BagCombinations.Distinct(selection, false);
        Assert.Equal(2, candidates.Count);

        var changes = candidates.Select(c => c.ToChange(selection, build, values)).ToList();
        Assert.Null(changes.Single(c => c.Gear!.Any(p => p.ItemId == 5899)).Modifiers);
        var regal = changes.Single(c => c.Gear!.Any(p => p.ItemId == 5885));
        Assert.Equal(3, regal.Modifiers!.Sum(m => m.Count));
        var bare = regal.ApplyTo(build);
        Assert.Equal(7, GearCapacity.Of(bare).ArmorPieces);

        bare.AddToBag(new BagItem(5899, 0));
        var back = BagSelection.For(bare, NoneLeftOut, NoneLocked, 1);
        var legendary = BagCombinations.Distinct(back, false).Select(c => c.ToChange(back, bare, values)).Single(c => c.Gear!.Any(p => p.ItemId == 5899));
        Assert.Equal(-3, legendary.Modifiers!.Sum(m => m.Count));
        Assert.True(new BuildModifiers(legendary.ApplyTo(bare)).Fits(new GearCapacity(6, 7, Weapon: true)));
    }

    [Fact]
    public void A_Slot_Above_16_Options_And_A_Bag_Above_The_Limit_Are_Errors()
    {
        var build = WinterReset();
        foreach (var item in GearItem.Of("Rime").Where(i => i.Kind == GearKind.Neck)) build.AddToBag(new BagItem(item.Id, 8));
        var most = BagSelection.For(build, NoneLeftOut, NoneLocked, 1);
        Assert.Equal(16, most.Options[GearSlot.Neck].Count);
        Assert.Equal(16, BagCombinations.Distinct(most, false).Count);

        var necks = most.Options[GearSlot.Neck];
        var over = most with { Options = new Dictionary<GearSlot, IReadOnlyList<GearPiece>>(most.Options) { [GearSlot.Neck] = [.. necks, new GearPiece(GearSlot.Neck, 1, 0)] } };
        Assert.Contains("neck has 17 options", Assert.Throws<SimEngineException>(() => BagCombinations.Distinct(over, false)).Message);

        foreach (var item in GearItem.Of("Rime")) build.AddToBag(new BagItem(item.Id, 8));
        var all = BagSelection.For(build, NoneLeftOut, NoneLocked, 1);
        Assert.True(BagCombinations.Count(all) > BagCombinations.CombinationLimit);
        Assert.Throws<SimEngineException>(() => BagCombinations.Distinct(all, false));
    }

    [Fact]
    public void The_Count_Stops_At_The_Largest_Long()
    {
        var options = GearSlots.All.ToDictionary(s => s, IReadOnlyList<GearPiece> (s) => [.. Enumerable.Range(1, 1000).Select(i => new GearPiece(s, i, 0))]);
        Assert.Equal(long.MaxValue, BagCombinations.Count(new BagSelection(options, 1) { Hero = "Rime" }));
    }

    [Fact]
    public void Every_Heros_Legendaries_Fit_In_The_Key()
    {
        Assert.All(Catalog.Heroes.Keys, hero =>
            Assert.InRange(GearItem.Of(hero).Where(i => i.Legendary).Select(i => i.Kind).Distinct().Count(), 1, LegendaryIds.Most));
    }

    [Fact]
    public void A_Cancelled_Enumeration_Stops()
    {
        var selection = BagSelection.For(WinterReset(), NoneLeftOut, NoneLocked, 1);
        Assert.Throws<OperationCanceledException>(() => BagCombinations.Distinct(selection, false, new CancellationToken(canceled: true)));
    }
}
