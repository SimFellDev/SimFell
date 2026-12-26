using System.Text.Json;
using FellowshipSim.Core.Customization;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Import;
using FellowshipSim.Engine;
using FellowshipSim.Engine.Ranking;
using FellowshipSim.UI.Jobs;
using FellowshipSim.UI.Pages;
using FellowshipSim.UI.Services;

namespace FellowshipSim.Tests;

public sealed class DroptimizerRunTests : IDisposable
{
    private static readonly JsonSerializerOptions Web = JsonSerializerOptions.Web;
    private static readonly SimSettings Settings = new(20, 20, DegreeOfParallelism: 4, Seed: 1);
    private static readonly IReadOnlyList<RankStage> Stages =
        [new(5, 100, 6, Precision: RankPrecision.Medium), new(2, 200, int.MaxValue, Precision: RankPrecision.High)];

    private readonly RankingEngine _engine = new();
    private readonly string _data = Path.Combine(Path.GetTempPath(), $"simfell-droptimizer-{Guid.NewGuid():N}");

    public void Dispose()
    {
        if (Directory.Exists(_data)) Directory.Delete(_data, recursive: true);
    }

    private Task<DroptimizerResult> Run(string hero, SimSettings settings, IReadOnlyList<string> dungeons, IProgress<RankingProgress>? progress = null, RankFocus? focus = null)
    {
        var profile = RankingFixture.Profile(hero);
        return DroptimizerRun.RunAsync(_engine, profile, settings, DungeonRun.Default, dungeons, new RankOptions(Stages, focus ?? RankFocus.DefaultOf(hero, settings), FullResults: 2), progress);
    }

    private static SavedSim Saved(DroptimizerResult result) => new("d1", "Droptimizer: x", result.Base.Build.Hero, result.Base.Build.Name,
        new SimProfile(result.Base, result.Settings).Format(), 1, result.Result.Results[0].Result, new DateTime(2026, 12, 25, 0, 0, 0, DateTimeKind.Utc),
        Settings: result.Settings, Ranking: result.ToSaved());

    [Fact]
    public async Task A_Run_Measures_The_Values_Then_Ranks_And_Its_Result_Round_Trips_Everywhere()
    {
        var dungeons = GearItem.DungeonsOf("Rime").Take(2).ToList();
        var progress = new Fractions();
        var result = await Run("Rime", Settings, dungeons, progress);

        Assert.True(result.Candidates.ChangesCapacity);
        Assert.Equal([ModifierValues.StageFor("Rime", new(RankMeasure.Dps), Settings.DurationSeconds, _engine.Requests[0].Candidates.Count)], _engine.Requests[0].Options.Stages);
        Assert.Equal(Stages, _engine.Requests[1].Options.Stages);
        Assert.Equal(2, _engine.Requests.Count);
        Assert.Equal(result.Candidates.Rows.Count, result.Result.Rows.Count);
        Assert.Equal(progress.Values.Order(), progress.Values);
        Assert.All(progress.Reports, r => Assert.Equal([RankPrecision.Medium, RankPrecision.High], r.Stages));
        Assert.Equal([RankingStep.ModifierValues, RankingStep.Candidates, RankingStep.FullResults], progress.Reports.Select(r => r.Step).Distinct());
        Assert.All(progress.Reports.Where(r => r.Step == RankingStep.ModifierValues), r => Assert.True(r.Stage == null && !r.Stages.Any(r.IsComplete)));
        foreach (var (at, stage) in result.Result.Stages.Index())
        {
            var reports = progress.Reports.Where(r => r.Stage == stage.Precision).ToList();
            Assert.All(reports, r => Assert.Equal(stage.Candidates, r.Candidates));
            Assert.Equal(reports.Select(r => r.CandidatesDone).Order(), reports.Select(r => r.CandidatesDone));
            Assert.Equal(reports.Select(r => r.Share).Order(), reports.Select(r => r.Share));
            Assert.Equal(stage.Candidates, reports[^1].CandidatesDone);
            Assert.Equal(1, reports[^1].Share);
            Assert.All(reports, r => Assert.Equal(at, r.Stages.Count(r.IsComplete)));
        }
        Assert.All(progress.Reports[^1].Stages, s => Assert.True(progress.Reports[^1].IsComplete(s)));
        Assert.InRange(progress.Values[^1], 0.99, 1);

        var saved = Saved(result);
        Assert.Equal("Droptimizer", saved.KindTitle);
        Assert.Equal(JsonSerializer.Serialize(saved, Web), JsonSerializer.Serialize(JsonSerializer.Deserialize<SavedSim>(JsonSerializer.Serialize(saved, Web), Web), Web));
        var library = new SimResultLibrary(new DiskBlobStore(_data));
        var visitor = new Visitor("a1b2", OwnsDataFolder: false);
        await library.SaveAsync(visitor, saved);
        Assert.Equal(JsonSerializer.Serialize(saved, Web), JsonSerializer.Serialize(await library.GetAsync(visitor, "d1"), Web));
        Assert.Equal("Droptimizer", RecentResult.Of(Assert.Single(await library.ListAsync(visitor))).Kind);
        await new DiskBlobStore(_data).DeleteAsync(visitor.Key("results/d1.summary.json"));
        Assert.Equal(RankingKind.Droptimizer, Assert.Single(await library.ListAsync(visitor)).Ranking);

        var file = SavedReportFile.Of(saved, "1");
        Assert.Null(file.Sim.Result);
        Assert.Equal(JsonSerializer.Serialize(saved, Web), JsonSerializer.Serialize(SavedReportFile.Read(JsonSerializer.Serialize(file, Web)), Web));

        var lines = RankingGroups.Lines(saved.Ranking!, result.Base.Build);
        var groups = RankingGroups.By(RankingGrouping.Dungeon, lines);
        Assert.Equal(dungeons.Order(), groups.Select(g => g.Title!).Order());
        Assert.All(groups, g => Assert.Equal(g.Lines.OrderBy(l => l.Place), g.Lines));
        var slots = RankingGroups.By(RankingGrouping.Slot, lines);
        Assert.Equal(lines.Count, slots.Sum(g => g.Lines.Count));
        Assert.Equal(1, slots[0].Lines[0].Place);

        foreach (var line in lines)
        {
            var text = new SimProfile(result.Base with { Build = line.Row.Change.ApplyTo(result.Base.Build) }, result.Settings).Format();
            Assert.True(new SimPageState().LoadSim(text));
        }
    }

    [Fact]
    public async Task An_Item_Of_Two_Picked_Dungeons_Is_Simmed_Once_And_Is_Under_Each()
    {
        var item = GearItem.Of("Rime").First(i => i is { Legendary: false, Kind: GearKind.Hands, Dungeons.Length: 2 });
        var result = await Run("Rime", Settings, item.Dungeons);
        Assert.Single(_engine.Requests[^1].Candidates, c => c.Change.Gear!.Any(p => p.ItemId == item.Id));
        var groups = RankingGroups.By(RankingGrouping.Dungeon, RankingGroups.Lines(result.ToSaved(), result.Base.Build));
        Assert.Equal(2, groups.Count);
        Assert.All(groups, g => Assert.Single(g.Lines, l => l.Row.Label == item.Name));
    }

    [Fact]
    public async Task A_Tank_Ranks_By_Ehrps_Lower_First_And_A_Fall_Is_A_Gain()
    {
        var result = await Run("Helena", Settings with { DurationSeconds = 60 }, GearItem.DungeonsOf("Helena").Take(1).ToList(), focus: new(RankMeasure.Ehrps, RankMeasure.Ehrps));
        Assert.Equal(RankMeasure.Ehrps, result.Focus.Measure);
        var rows = result.Result.Rows;
        Assert.All(rows.GroupBy(r => r.LastStage), stage => Assert.Equal(stage.OrderBy(r => r.Mean).Select(r => r.CandidateId), stage.Select(r => r.CandidateId)));
        var lower = new RankRow(1, 90, 1, 100, 1);
        var higher = new RankRow(2, 110, 1, 100, 1);
        var against = new RankRow(null, 100, 1, 100, 1);
        Assert.Equal(10, RankComparison.Gain(RankMeasure.Ehrps, lower, against));
        Assert.Equal(1, RankComparison.Verdict(RankMeasure.Ehrps, lower, against));
        Assert.Equal(-10, RankComparison.Gain(RankMeasure.Ehrps, higher, against));
        Assert.Equal(-1, RankComparison.Verdict(RankMeasure.Ehrps, higher, against));
        Assert.Equal(-10, RankComparison.Gain(RankMeasure.Dps, lower, against));
    }

    [Fact]
    public void Two_Rows_With_No_Paired_Margin_Tie_Up_To_The_Root_Of_The_Sum_Of_Their_Squared_Margins()
    {
        var row = new RankRow(1, 100, 3, 100, 1);
        Assert.True(RankComparison.Tie(row, new RankRow(2, 105, 4, 100, 1)));
        Assert.False(RankComparison.Tie(row, new RankRow(2, 105.01, 4, 100, 1)));
        var paired = row with { GainMargin = 1, BestMargin = 2 };
        Assert.False(RankComparison.Tie(paired, new RankRow(null, 101.5, 4, 100, 1)));
        Assert.True(RankComparison.TiesTheBest(paired, new RankRow(2, 101.5, 4, 100, 1)));
        Assert.False(RankComparison.TiesTheBest(paired, new RankRow(2, 102.5, 4, 100, 1)));
        Assert.True(RankComparison.TiesTheBest(row, new RankRow(2, 105, 4, 100, 1)));
    }

    [Fact]
    public async Task The_Value_Of_A_Modifier_Worn_Is_The_Loss_Without_It_And_Of_Another_The_Gain_With_It()
    {
        var profile = RankingFixture.Profile("Rime");
        _engine.MeanOf = c => c == null ? 1000 : c.Change.Modifiers![0].Count < 0 ? 990 : 1007;
        var values = await ModifierValues.MeasureAsync(_engine, profile, Settings, new(RankMeasure.Dps));
        var worn = new BuildModifiers(profile.Build).All();
        Assert.Equal(BuildModifiers.Options("Rime").Keys.ToHashSet(), values.Keys.ToHashSet());
        Assert.All(values, v => Assert.Equal(worn.ContainsKey(v.Key) ? 10 : 7, v.Value));
        var ehrps = await ModifierValues.MeasureAsync(_engine, profile, Settings, new(RankMeasure.Ehrps, RankMeasure.Ehrps));
        Assert.All(ehrps, v => Assert.Equal(worn.ContainsKey(v.Key) ? -10 : -7, v.Value));
    }

    [Fact]
    public async Task A_Build_With_No_Gear_And_Dungeons_With_No_Drop_Are_Errors()
    {
        var bare = SimcProfile.Parse("rime=\"x\"\n");
        Assert.Equal(DroptimizerRun.NoGearProblem,
            (await Assert.ThrowsAsync<SimEngineException>(() => DroptimizerRun.RunAsync(_engine, bare, Settings, DungeonRun.Default, GearItem.DungeonsOf("Rime")))).Message);
        Assert.Equal(DroptimizerRun.NoCandidatesProblem, (await Assert.ThrowsAsync<SimEngineException>(() => Run("Rime", Settings, []))).Message);
    }

    [Fact]
    public void A_Saved_Ranking_Has_The_Best_500_Rows_And_Counts_The_Rest()
    {
        var rows = Enumerable.Range(1, 720).Select(i => new RankRow(i, 2000 - i, 1, 100, 1)).ToList();
        var ranking = SavedRanking.Of(RankingKind.BestInBag, new(RankMeasure.Dps), new RankResult(new RankRow(null, 1000, 1, 100, 1), rows, [], []),
            [.. rows.AsEnumerable().Reverse().Select(r => new SavedRankingRow(r.CandidateId!.Value, "", "", new BuildChange(), []))], Settings, []);
        Assert.Equal(500, ranking.Rows.Count);
        Assert.Equal(500, ranking.Result.Rows.Count);
        Assert.Equal(220, ranking.LeftOutRows);
        Assert.Equal(Enumerable.Range(1, 500), ranking.Rows.Select(r => r.Id));
        var view = new RankingView(ranking, SimcProfile.Parse("rime=\"x\"\n").Build, System.Globalization.CultureInfo.InvariantCulture);
        Assert.Equal("At least 500 of 720", view.BetterText);
    }

    [Fact]
    public async Task A_Report_Above_The_Limit_Leaves_Out_Full_Results_From_The_Worst()
    {
        var saved = Saved(await Run("Rime", Settings, GearItem.DungeonsOf("Rime").Take(1).ToList()));
        Assert.Equal(3, saved.Ranking!.Result.Results.Count);
        var whole = SavedReportFile.GzipWithinLimit(saved, "1").Length;
        var less = SavedReportFile.GzipWithinLimit(saved, "1", whole - 1);
        Assert.Equal(SavedReportFile.Of(saved with { Ranking = saved.Ranking.WithFullResults(1) }, "1").ToGzip(), less);
        Assert.Equal([null, saved.Ranking.Result.Rows[0].CandidateId], saved.Ranking.WithFullResults(1).Result.Results.Select(r => r.CandidateId));
    }

    [Fact]
    public void A_Saved_Sim_From_Before_Rankings_Has_None()
    {
        var saved = JsonSerializer.Deserialize<SavedSim>(
            """{"id":"s1","title":"t","hero":"Rime","profileName":"x","profile":"","targets":1,"result":{"meanDps":5,"abilityDps":{}},"createdAt":"2026-11-20T00:00:00Z"}""", Web)!;
        Assert.Null(saved.Ranking);
        Assert.Equal("Sim", saved.KindTitle);
        Assert.Null(SavedSimSummary.Of(saved).Ranking);
    }

    [Fact]
    public void The_Page_Counts_The_Candidates_Of_The_Dungeons_Picked()
    {
        var state = new SimPageState();
        Assert.Equal(0, state.DropCandidateCount);
        state.UseBuild(RankingFixture.Profile("Rime").Build);
        state.LeftOutDungeons.Clear();
        var every = state.DropCandidateCount;
        Assert.Equal(state.DropDungeons, state.PickedDungeons);
        state.LeftOutDungeons.UnionWith(state.DropDungeons.Skip(1));
        Assert.InRange(state.DropCandidateCount, 1, every - 1);
        state.LeftOutDungeons.UnionWith(state.DropDungeons);
        Assert.Equal(0, state.DropCandidateCount);
    }

    private sealed class Fractions : IProgress<RankingProgress>
    {
        public List<RankingProgress> Reports { get; } = [];

        public IReadOnlyList<double> Values => [.. Reports.Select(r => r.Fraction)];

        public void Report(RankingProgress value)
        {
            lock (Reports) Reports.Add(value);
        }
    }
}
