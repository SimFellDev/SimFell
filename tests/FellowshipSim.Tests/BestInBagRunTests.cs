using System.Text.Json;
using FellowshipSim.Core.Customization;
using FellowshipSim.Core.Import;
using FellowshipSim.Engine;
using FellowshipSim.Engine.Ranking;
using FellowshipSim.UI.Jobs;
using FellowshipSim.UI.Pages;
using FellowshipSim.UI.Services;

namespace FellowshipSim.Tests;

public class BestInBagRunTests
{
    private static readonly JsonSerializerOptions Web = JsonSerializerOptions.Web;
    private static readonly SimSettings Settings = new(20, 20, DegreeOfParallelism: 4, Seed: 1);
    private static readonly IReadOnlyList<RankStage> Stages = [new(5, 100, 6), new(2, 200, int.MaxValue)];

    private readonly RankingEngine _engine = new();

    private static SimcProfile WithBag(string hero, params BagItems[] bag)
    {
        var profile = RankingFixture.Profile(hero);
        foreach (var (kind, count) in bag)
        {
            foreach (var item in GearItem.Of(hero).Where(i => i.Kind == kind && !i.Legendary && profile.Build.Gear.All(p => p.ItemId != i.Id)).Take(count))
            {
                profile.Build.AddToBag(new BagItem(item.Id, item.MaxTempers));
            }
        }
        return profile;
    }

    private static RankOptions Options(SimcProfile profile, SimSettings settings) =>
        new(Stages, RankFocus.DefaultOf(profile.Build.Hero, settings), FullResults: 2);

    private Task<BestInBagResult> Run(SimcProfile profile, BagPicks? picks = null, int limit = 1000) =>
        BestInBagRun.RunAsync(_engine, profile, Settings, picks ?? BagPicks.Every, limit, Options(profile, Settings));

    [Fact]
    public async Task The_Best_Of_200_Combinations_Simmed_In_Full_Or_A_Tie_Of_It_Is_The_Best_Row()
    {
        var profile = WithBag("Rime", new BagItems(GearKind.Neck, 4), new BagItems(GearKind.Back, 4), new BagItems(GearKind.Weapon, 1), new BagItems(GearKind.Hands, 1), new BagItems(GearKind.Feet, 1));
        var settings = new SimSettings(300, 30, DegreeOfParallelism: 8, Seed: 1);
        var result = await BestInBagRun.RunAsync(_engine, profile, settings, BagPicks.Every, 1000,
            new RankOptions([new(3, 300, 50), new(1, 1500, 10), new(0.5, 3000, int.MaxValue)], new(RankMeasure.Dps), 1));
        Assert.Equal(200, result.Counts.Combinations);

        var selection = BagPicks.Every.SelectionOf(profile.Build, 1);
        var full = new List<FullSim>();
        foreach (var pieces in Enumerate(selection))
        {
            var sim = await _engine.SimulateAsync(profile with { Build = new BuildChange(Gear: pieces).ApplyTo(profile.Build) }, settings);
            full.Add(new FullSim(Totals(pieces), sim.MeanDps, sim.Margin));
        }
        Assert.Equal(200, full.Count);
        var best = full.MaxBy(f => f.Mean)!;
        var bestRow = result.Candidates.Single(c => c.Id == result.Result.Rows[0].CandidateId);
        var top = full.First(f => f.Totals == Totals(bestRow.Change.Gear!));
        Assert.True(best.Mean - top.Mean <= Math.Sqrt(best.Margin * best.Margin + top.Margin * top.Margin), $"{best} is above {top}");
        Assert.True(full.Average(f => f.Mean) + 3 * top.Margin < top.Mean);
    }

    private static IEnumerable<IReadOnlyList<GearPiece>> Enumerate(BagSelection selection)
    {
        IEnumerable<IReadOnlyList<GearPiece>> all = [[]];
        foreach (var options in selection.Options.OrderBy(o => o.Key).Select(o => o.Value))
        {
            all = all.SelectMany(_ => options, IReadOnlyList<GearPiece> (gear, piece) => [.. gear, piece]).ToList();
        }
        return all;
    }

    private static string Totals(IReadOnlyList<GearPiece> gear)
    {
        var build = new CharacterBuild { Hero = "Rime" };
        build.WearGear(gear);
        return $"{build.GearTotals()} {build.WeaponAbilityId} {Math.Min(build.Relic1ItemId, build.Relic2ItemId)} {Math.Max(build.Relic1ItemId, build.Relic2ItemId)}";
    }

    [Fact]
    public async Task The_Gear_Worn_Is_The_Base_And_No_Other_Row()
    {
        var profile = WithBag("Rime", new BagItems(GearKind.Back, 1), new BagItems(GearKind.Ring, 1));
        foreach (var piece in profile.Build.Gear) profile.Build.AddToBag(new BagItem(piece.ItemId, piece.Tempers));
        var result = await Run(profile);
        Assert.Equal(new BagCounts(6, 6, 5), result.Counts);
        Assert.Equal(5, result.Result.Rows.Count);
        Assert.All(result.Candidates, c => Assert.NotEmpty(c.Change.ChangedPieces(result.Base.Build)));

        var tank = await Run(WithBag("Helena", new BagItems(GearKind.Back, 1)));
        Assert.Equal(new BagCounts(2, 2, 1), tank.Counts);
        Assert.Equal(new RankFocus(RankMeasure.Balance, RankMeasure.Ehrps), tank.Focus);
    }

    [Fact]
    public async Task The_Bags_Better_Copy_Of_A_Worn_Item_Is_A_Row_And_The_Gear_Worn_Is_The_Base()
    {
        var profile = RankingFixture.Profile("Rime");
        var top = profile.Build.Gear.Single(p => p.Slot == GearSlot.Back);
        profile.Build.WearGear([.. profile.Build.Gear.Where(p => p != top), top with { ItemLevel = 240, Rarity = GearRarity.Epic, Tempers = 3 }]);
        profile.Build.AddToBag(top.ToBagItem());

        var candidate = Assert.Single((await Run(profile)).Candidates);
        Assert.Equal(top, Assert.Single(candidate.Change.ChangedPieces(profile.Build)));

        var other = GearItem.Of("Rime").First(i => i.Kind == GearKind.Back && i.Id != top.ItemId);
        profile.Build.Bag = [new BagItem(other.Id, 2, 180, GearRarity.Rare)];
        Assert.Equal(new BagCounts(2, 2, 1), (await Run(profile)).Counts);
    }

    [Fact]
    public async Task A_Locked_Slot_Keeps_Its_Item_And_An_Item_Left_Out_Is_In_No_Row()
    {
        var profile = WithBag("Rime", new BagItems(GearKind.Back, 1), new BagItems(GearKind.Hands, 2));
        var hands = profile.Build.Bag.Select(b => b.ItemId).Where(id => GearItem.Find("Rime", id)!.Kind == GearKind.Hands).ToList();
        var back = profile.Build.Gear.Single(p => p.Slot == GearSlot.Back);
        var result = await Run(profile, new BagPicks(new HashSet<int> { hands[0] }, new HashSet<GearSlot> { GearSlot.Back }));
        var only = Assert.Single(result.Candidates);
        Assert.Contains(back, only.Change.Gear!);
        Assert.Equal(hands[1], Assert.Single(only.Change.ChangedPieces(result.Base.Build)).ItemId);
    }

    [Fact]
    public async Task Relics_And_A_Weapon_With_No_Tempers_Stay_In_Each_Candidate_That_Does_Not_Change_Them()
    {
        var profile = WithBag("Rime", new BagItems(GearKind.Back, 1), new BagItems(GearKind.Weapon, 1));
        var build = profile.Build;
        var (firstRelic, secondRelic, weapon) = (build.Relic1ItemId, build.Relic2ItemId, build.WeaponAbilityId);
        build.Gear.RemoveAll(p => p.Slot is GearSlot.Relic1 or GearSlot.Relic2 or GearSlot.Weapon);

        var result = await Run(profile);
        Assert.Equal(3, result.Candidates.Count);
        var builds = result.Candidates.Select(c => c.Change.ApplyTo(result.Base.Build)).Append(result.Base.Build).ToList();
        Assert.All(builds, b => Assert.Equal([firstRelic, secondRelic], new[] { b.Relic1ItemId, b.Relic2ItemId }));
        Assert.Equal(2, builds.Count(b => b.WeaponAbilityId == weapon));
        Assert.All(builds, b => Assert.NotEqual(0, b.WeaponAbilityId));
    }

    [Fact]
    public async Task The_Modifier_Values_Are_Measured_Only_For_A_Bag_That_Changes_The_Capacity()
    {
        var progress = new Fractions();
        await Run(WithBag("Rime", new BagItems(GearKind.Back, 1)));
        Assert.Single(_engine.Requests);

        _engine.Requests.Clear();
        var legendary = RankingFixture.Profile("Rime").Build.Gear.Single(p => GearItem.Find("Rime", p.ItemId)!.Legendary);
        var profile = WithBag("Rime", new BagItems(GearSlots.Kind(legendary.Slot), 1));
        var result = await BestInBagRun.RunAsync(_engine, profile, Settings, BagPicks.Every, 1000, Options(profile, Settings), progress);
        Assert.Equal([ModifierValues.StageFor("Rime", new(RankMeasure.Dps), Settings.DurationSeconds, _engine.Requests[0].Candidates.Count)], _engine.Requests[0].Options.Stages);
        Assert.Equal(2, _engine.Requests.Count);
        var candidate = Assert.Single(result.Candidates);
        Assert.Equal(3, candidate.Change.Modifiers!.Sum(m => m.Count));
        Assert.True(new BuildModifiers(candidate.Change.ApplyTo(profile.Build)).Fits(new GearCapacity(7, 7, Weapon: true)));
        Assert.Equal(progress.Values.Order(), progress.Values);
    }

    [Fact]
    public async Task A_Change_From_A_Legendary_Leaves_The_Slots_The_Player_Left_Empty()
    {
        var legendary = RankingFixture.Profile("Rime").Build.Gear.Single(p => GearItem.Find("Rime", p.ItemId)!.Legendary);
        var profile = WithBag("Rime", new BagItems(GearSlots.Kind(legendary.Slot), 1));
        profile.Build.StatEnchants.Clear();
        profile.Build.StatEnchantCounts.Clear();
        var candidate = Assert.Single((await Run(profile)).Candidates);
        Assert.Equal(3, candidate.Change.Modifiers!.Sum(m => m.Count));
    }

    [Fact]
    public async Task A_Bag_With_Nothing_To_Try_Is_An_Error()
    {
        var profile = RankingFixture.Profile("Rime");
        profile.Build.Bag.Clear();
        Assert.Equal(BestInBagRun.EmptyBagProblem, (await Assert.ThrowsAsync<SimEngineException>(() => Run(profile))).Message);
        foreach (var piece in profile.Build.Gear) profile.Build.AddToBag(new BagItem(piece.ItemId, piece.Tempers));
        Assert.Equal(BestInBagRun.NoCandidatesProblem, (await Assert.ThrowsAsync<SimEngineException>(() => Run(profile))).Message);
        Assert.Equal(DroptimizerRun.NoGearProblem, (await Assert.ThrowsAsync<SimEngineException>(() => Run(SimcProfile.Parse("rime=\"x\"\n")))).Message);

        foreach (var item in GearItem.Of("Rime")) profile.Build.AddToBag(new BagItem(item.Id, 8));
        var problem = BestInBagRun.ProblemOf(profile.Build, BagPicks.Every.SelectionOf(profile.Build, 1))!;
        Assert.Contains("the most is 10,000,000. The slots with the most options: Neck (", problem);
    }

    [Fact]
    public async Task A_Saved_Result_Round_Trips_With_Its_Counts_And_Each_Row_Loads_Its_Gear()
    {
        var result = await Run(WithBag("Rime", new BagItems(GearKind.Back, 1), new BagItems(GearKind.Hands, 1), new BagItems(GearKind.Feet, 1)));
        var saved = result.ToSaved();
        Assert.Equal(result.Counts, saved.Bag);
        Assert.Equal(7, saved.Rows.Count);
        Assert.Equal(JsonSerializer.Serialize(saved, Web), JsonSerializer.Serialize(JsonSerializer.Deserialize<SavedRanking>(JsonSerializer.Serialize(saved, Web), Web), Web));
        Assert.Contains(saved.Rows, r => r.Label.EndsWith(" and 1 more") && r.Detail.StartsWith("3 changed pieces"));
        foreach (var row in saved.Rows)
        {
            var state = new SimPageState();
            Assert.True(state.LoadSim(new SimProfile(result.Base with { Build = row.Change.ApplyTo(result.Base.Build) }, result.Settings).Format()));
            Assert.Equal(row.Change.Gear!.OrderBy(p => p.Slot), state.Build.Gear.OrderBy(p => p.Slot));
        }
    }

    private static SavedRanking Ranking(CharacterBuild build, params RowOf[] rows)
    {
        var results = rows.Select((r, i) => new RankRow(i + 1, r.Mean, 3, 100, 1)).ToList();
        return new SavedRanking(RankingKind.BestInBag, RankMeasure.Dps, new RankResult(new RankRow(null, 1000, 4, 100, 1), results, [], []),
            [.. rows.Select((r, i) => new SavedRankingRow(i + 1, "", "", new BuildChange(Gear: [.. build.Gear.Select((p, at) => at < r.Changed ? p with { Tempers = -1 } : p)]), []))],
            Settings, 0, []);
    }

    [Fact]
    public void The_Ties_Of_The_Best_Row_Are_One_Group_With_The_Fewest_Changed_Pieces_First()
    {
        var build = RankingFixture.Profile("Rime").Build;
        var ranking = Ranking(build, new RowOf(1100, 5), new RowOf(1099, 2), new RowOf(1098, 3), new RowOf(1050, 1), new RowOf(900, 1));
        var groups = RankingGroups.OfBag(ranking, RankingGroups.Lines(ranking, build));
        Assert.Equal(["The best and its ties", "Other combinations"], groups.Select(g => g.Title));
        Assert.Equal([2, 3, 1], groups[0].Lines.Select(l => l.Place));
        Assert.Equal([4, 5], groups[1].Lines.Select(l => l.Place));
    }

    [Fact]
    public void With_Nothing_Better_The_Ties_Are_The_Gear_Worns()
    {
        var build = RankingFixture.Profile("Rime").Build;
        var ranking = Ranking(build, new RowOf(1004, 5), new RowOf(999, 2), new RowOf(900, 1));
        var groups = RankingGroups.OfBag(ranking, RankingGroups.Lines(ranking, build));
        Assert.Equal(["Ties of the gear worn", "Other combinations"], groups.Select(g => g.Title));
        Assert.Equal([2, 1], groups[0].Lines.Select(l => l.Place));

        var worse = Ranking(build, new RowOf(900, 1));
        Assert.Equal(["The best: the gear worn", "Other combinations"], RankingGroups.OfBag(worse, RankingGroups.Lines(worse, build)).Select(g => g.Title));
    }

    [Fact]
    public void The_Page_Keeps_The_Items_Unchecked_And_The_Slots_Locked_Until_Another_Hero_Is_Built()
    {
        var state = new SimPageState();
        Assert.Equal(DroptimizerRun.NoGearProblem, state.BagProblem);
        var build = WithBag("Rime", new BagItems(GearKind.Hands, 1)).Build;
        state.UseBuild(build);
        Assert.Null(state.BagProblem);
        state.LeftOutItems.Add(build.Bag[^1].ItemId);
        state.LockedSlots.Add(GearSlot.Back);
        Assert.Equal(BestInBagRun.NoCandidatesProblem, state.BagProblem);

        state.Tab = SimTab.Hero;
        state.Tab = SimTab.Modes;
        state.UseBuild(build.Copy());
        Assert.Equal([build.Bag[^1].ItemId], state.LeftOutItems);
        Assert.Equal([GearSlot.Back], state.LockedSlots);

        state.UseBuild(RankingFixture.Profile("Mara").Build);
        Assert.Empty(state.LeftOutItems);
        Assert.Empty(state.LockedSlots);
    }

    private readonly record struct BagItems(GearKind Kind, int Items);

    private readonly record struct RowOf(double Mean, int Changed);

    private sealed record FullSim(string Totals, double Mean, double Margin);

    private sealed class Fractions : IProgress<RankingProgress>
    {
        public List<double> Values { get; } = [];

        public void Report(RankingProgress value)
        {
            lock (Values) Values.Add(value.Fraction);
        }
    }
}
