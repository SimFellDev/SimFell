using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using FellowshipSim.Cli;
using FellowshipSim.Core.Import;
using FellowshipSim.Engine;
using FellowshipSim.Engine.Ranking;
using FellowshipSim.Logs;
using FellowshipSim.Reports;
using FellowshipSim.UI.Pages;

namespace FellowshipSim.Tests;

public sealed class CliRankingTests : IDisposable
{
    private const string Profile = "--profile rime.simc ";

    private static readonly JsonSerializerOptions Web = JsonSerializerOptions.Web;

    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"simfell-rank-{Guid.NewGuid():N}");

    public CliRankingTests() => Directory.CreateDirectory(_folder);

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private static string[] Split(string commandLine) =>
        [.. Regex.Matches(commandLine, "'([^']*)'|\\S+").Select(m => m.Groups[1].Success ? m.Groups[1].Value : m.Value)];

    private static CliOptions Options(string commandLine)
    {
        var parse = new SimfellCommand().Parse(Split(Profile + commandLine), SimfellCommand.ParserConfiguration);
        Assert.Empty(parse.Errors);
        return CliOptions.Of(parse);
    }

    private static string Error(string commandLine) =>
        string.Join('\n', new SimfellCommand().Parse(Split(Profile + commandLine), SimfellCommand.ParserConfiguration).Errors.Select(e => e.Message));

    private static int Run(params string[] args) => (int)typeof(CliOptions).Assembly.EntryPoint!.Invoke(null, [args])!;

    private static SimcProfile WithBag(string hero = "Rime")
    {
        var profile = RankingFixture.Profile(hero);
        foreach (var kind in new[] { GearKind.Back, GearKind.Hands })
        {
            foreach (var item in GearItem.Of(hero).Where(i => i.Kind == kind && !i.Legendary && profile.Build.Gear.All(p => p.ItemId != i.Id)).Take(2))
                profile.Build.AddToBag(new BagItem(item.Id, item.MaxTempers));
        }
        return profile;
    }

    private static double Score(CharacterBuild build)
    {
        var totals = build.GearTotals();
        return 1000 + totals.Crit * 3 + totals.Haste * 2 + totals.Expertise + build.SocketedGemIds.Sum() + build.Augmentations.Sum(a => a.Id % 7 * a.Rank);
    }

    private static SimPageState PageOf(SimProfile sim)
    {
        var page = new SimPageState();
        Assert.True(page.LoadSim(sim.Format()));
        return page;
    }

    private static async Task AssertPageRows(string commandLine, SimcProfile profile, Action<SimPageState> choose, Func<ISimEngine, SimProfile, SimPageState, Task<SavedRanking>> pageRun)
    {
        var options = Options(commandLine + " --iterations 2 --duration 10 --threads 2 --seed 5");
        var sim = options.Read(profile.Format());
        var page = PageOf(options.Read(profile.Format()));
        choose(page);
        var pageSim = SimProfile.Parse(page.SimProfileText(page.Build, page.ActionListText!));

        var command = await options.Ranking!.RunAsync(new RankingEngine { ScoreOf = Score }, sim);
        var expected = await pageRun(new RankingEngine { ScoreOf = Score }, pageSim, page);

        Assert.NotEmpty(expected.Rows);
        Assert.Equal(JsonSerializer.Serialize(expected.Rows, Web), JsonSerializer.Serialize(command.Ranking.Rows, Web));
        Assert.Equal(JsonSerializer.Serialize(expected.Result.Rows, Web), JsonSerializer.Serialize(command.Ranking.Result.Rows, Web));
        Assert.Equal(JsonSerializer.Serialize(expected.Drops, Web), JsonSerializer.Serialize(command.Ranking.Drops, Web));
        Assert.Equal(JsonSerializer.Serialize(expected.Customizations, Web), JsonSerializer.Serialize(command.Ranking.Customizations, Web));
        Assert.Equal(expected.Bag, command.Ranking.Bag);
    }

    private static async Task<SavedRanking> PageDrops(ISimEngine engine, SimProfile sim, SimPageState page) =>
        (await DroptimizerRun.RunAsync(engine, sim.Profile, sim.Settings, page.DropRun, page.PickedDungeons)).ToSaved();

    [Fact]
    public Task Droptimizer_Has_The_Pages_Rows_With_The_Default_Dungeons() =>
        AssertPageRows("--rank droptimizer", RankingFixture.Profile("Rime"), _ => { }, PageDrops);

    [Fact]
    public Task Droptimizer_Has_The_Pages_Rows_With_Its_Options_And_Dungeons_In_Any_Order() =>
        AssertPageRows("--rank droptimizer --from wyrmheart --from 'Silken Hollow' --difficulty 5 --drop-tempers 3", RankingFixture.Profile("Rime"), page =>
        {
            page.DropRun = new DungeonRun(League.Eternal, 5);
            page.DropTempers = 3;
            page.LeftOutDungeons.Clear();
            page.LeftOutDungeons.UnionWith(page.DropDungeons.Except(["Wyrmheart", "Silken Hollow"]));
        }, PageDrops);

    [Fact]
    public Task Best_In_Bag_Has_The_Pages_Rows()
    {
        var profile = WithBag();
        var leftOut = profile.Build.Bag[0].ItemId;
        return AssertPageRows($"--rank best-in-bag --leave-out {leftOut} --lock hands", profile, page =>
        {
            page.LeftOutItems.Add(leftOut);
            page.LockedSlots.Add(GearSlot.Hands);
        }, async (engine, sim, page) => (await BestInBagRun.RunAsync(engine, sim.Profile, sim.Settings, page.BagPicks, CandidateLimits.Desktop.For(page.RankFocus))).ToSaved());
    }

    [Fact]
    public Task Customizations_Have_The_Pages_Rows() =>
        AssertPageRows("--rank customizations --kinds gems,stat-enchants --rounds 2", RankingFixture.Profile("Rime"), page =>
        {
            page.LeftOutKinds.UnionWith(CustomizationKinds.All.Except([CustomizationKind.Gems, CustomizationKind.StatEnchants]));
            page.MostRounds = 2;
        }, async (engine, sim, page) => (await CustomizationRun.RunAsync(engine, sim.Profile, sim.Settings, page.CustomizationOptions)).ToSaved());

    [Fact]
    public async Task The_Commands_Json_Is_The_Saved_Ranking_Of_The_Pages_Run_On_The_Real_Engine()
    {
        var profile = WithBag() with { ActionList = "actions=frost_bolt\n" };
        var path = Path.Combine(_folder, "rime.simc");
        File.WriteAllText(path, profile.Format());
        var output = Path.Combine(_folder, "ranking.json");
        string[] fight = ["--iterations", "2", "--duration", "5", "--threads", "4", "--seed", "3"];

        Assert.Equal(0, Run(["--profile", path, "--rank", "best-in-bag", "--lock", "back", .. fight, "--format", "json", "--output", output]));

        var sim = Options("--iterations 2 --duration 5 --threads 4 --seed 3").Read(profile.Format());
        var expected = (await BestInBagRun.RunAsync(new LocalSimEngine(), sim.Profile, sim.Settings, new BagPicks(new HashSet<int>(), new HashSet<GearSlot> { GearSlot.Back }), CandidateLimits.Desktop.Dps)).ToSaved();
        Assert.Equal(2, expected.Rows.Count);
        var written = JsonSerializer.Deserialize<SavedRanking>(File.ReadAllText(output), Web)!;
        Assert.True(written.Details!.Seconds > 0);
        Assert.Equal(EngineVersion.Text, written.Details.EngineVersion);
        Assert.Equal(JsonSerializer.Serialize(expected, Web), JsonSerializer.Serialize(written with { Details = null }, Web));
    }

    [Fact]
    public void Each_Option_Sets_Its_Part_Of_The_Ranking()
    {
        var pinnacle = Options("--rank droptimizer --league pinnacle --difficulty 19").Ranking!;
        Assert.Equal(new DungeonRun(League.Pinnacle, 19), pinnacle.Run);
        Assert.Null(pinnacle.From);
        Assert.Equal(new DungeonRun(League.Casual, 3, GearRarity.Rare), Options("--rank droptimizer --league Casual --difficulty hardcore --drop-rarity rare").Ranking!.Run);
        Assert.Equal(new DungeonRun(League.Casual, 1), Options("--rank droptimizer --league casual").Ranking!.Run);
        Assert.Equal(new DungeonRun(League.Eternal, 7), Options("--rank droptimizer").Ranking!.Run);
        Assert.Equal(["Xul, The Blood Monolith"], Options("--rank droptimizer --from 'xul, the blood monolith'").Ranking!.From!);
        Assert.Equal(["drop_tempers=4", "max_legendaries=2"], Options("--rank droptimizer --max-legendaries 2 --drop-tempers 4").Lines);
        Assert.Equal(["drop_tempers=max"], Options("--rank droptimizer --drop-tempers max").Lines);

        var bag = Options("--rank best-in-bag --leave-out 5798 --leave-out 5800 --lock Head --lock ring2 --candidates 400").Ranking!;
        Assert.Equal([5798, 5800], bag.LeftOut.Order());
        Assert.Equal([GearSlot.Head, GearSlot.Ring2], bag.Locked.Order());
        Assert.Equal(400, bag.Candidates);

        var customizations = Options("--rank customizations --kinds 'gem-power, sigils' --rounds 3").Ranking!.Customizations;
        Assert.Equal([CustomizationKind.GemPower, CustomizationKind.Sigils], customizations.Kinds.Order());
        Assert.Equal(3, customizations.MostRounds);
        Assert.Equal(CustomizationKinds.All.Order(), Options("--rank customizations").Ranking!.Customizations.Kinds.Order());
    }

    [Theory]
    [InlineData("--from Wyrmheart", "droptimizer")]
    [InlineData("--league Eternal", "droptimizer")]
    [InlineData("--difficulty 7", "droptimizer")]
    [InlineData("--drop-rarity Epic", "droptimizer")]
    [InlineData("--drop-tempers max", "droptimizer")]
    [InlineData("--leave-out 5798", "best-in-bag")]
    [InlineData("--lock head", "best-in-bag")]
    [InlineData("--candidates 400", "best-in-bag")]
    [InlineData("--kinds gems", "customizations")]
    [InlineData("--rounds 3", "customizations")]
    public void An_Option_Without_Its_Ranking_Exits_With_2_And_Names_The_Ranking(string option, string ranking)
    {
        var message = $"{option.Split(' ')[0]} is an option of --rank {ranking}.";
        Assert.Contains(message, Error(option));
        Assert.Contains(message, Error($"{option} --rank {(ranking == "customizations" ? "droptimizer" : "customizations")}"));
        Assert.Equal(2, Run(Split(Profile + option)));
    }

    [Theory]
    [InlineData("--max-legendaries 2", "no --rank")]
    [InlineData("--rank bags", "droptimizer, best-in-bag, customizations")]
    [InlineData("--rank droptimizer --league Gold", "Eternal, Pinnacle, Casual")]
    [InlineData("--rank droptimizer --difficulty 51", "1 to 50")]
    [InlineData("--rank droptimizer --league casual --difficulty 9", "Beginner, Experienced, Hardcore")]
    [InlineData("--rank droptimizer --league casual --drop-rarity Legendary", "Uncommon, Rare, Epic, Regal")]
    [InlineData("--rank droptimizer --drop-rarity Epic", "Casual run")]
    [InlineData("--rank droptimizer --league Pinnacle --from Wyrmheart", "Eternal run")]
    [InlineData("--rank droptimizer --from Nowhere", "Wyrmheart")]
    [InlineData("--rank droptimizer --drop-tempers -1", "max or a whole number")]
    [InlineData("--rank best-in-bag --lock ring", "ring1, ring2")]
    [InlineData("--rank best-in-bag --leave-out cape", "an item ID")]
    [InlineData("--rank best-in-bag --candidates 229", "at least 230")]
    [InlineData("--rank customizations --kinds gems,hats", "stat-enchants")]
    [InlineData("--rank customizations --rounds 0", "at least 1")]
    [InlineData("--focus dps", "no --rank")]
    [InlineData("--rank droptimizer --focus tanking", "dps, self-sustain")]
    [InlineData("--rank droptimizer --max-legendaries 0", "at least 1")]
    [InlineData("--loss-limit 5", "no --rank")]
    [InlineData("--rank droptimizer --loss-limit 100", "from 0 up to below 100")]
    [InlineData("--rank droptimizer --loss-limit -1", "from 0 up to below 100")]
    [InlineData("--rank droptimizer --loss-limit five", "from 0 up to below 100")]
    [InlineData("--rank droptimizer --focus dps --loss-limit 5", "--loss-limit is for --focus balance, not 'dps'")]
    [InlineData("--rank droptimizer --profile other.simc", "one profile")]
    public void A_Value_Outside_The_Valid_Ones_Exits_With_2_And_Names_Them(string commandLine, string message)
    {
        Assert.Contains(message, Error(commandLine));
        Assert.Equal(2, Run(Split(Profile + commandLine)));
    }

    [Fact]
    public void A_Loss_Limit_Is_For_A_Sim_With_The_Balance_Focus()
    {
        var options = Options("--rank droptimizer --loss-limit 2.5");
        SimProfile Of(string hero, bool incomingDamage) => new(RankingFixture.Profile(hero), new SimSettings(2, 10, IncomingDamage: incomingDamage));
        Assert.Equal(2.5, options.Ranking!.LossLimitFor(Of("Helena", incomingDamage: true)));
        Assert.Null(Options("--rank droptimizer").Ranking!.LossLimitFor(Of("Rime", incomingDamage: true)));
        Assert.Contains("Rime sim has the dps focus", Assert.Throws<CliUsageException>(() => options.Ranking.LossLimitFor(Of("Rime", incomingDamage: true))).Message);
        Assert.Contains("with incoming damage", Assert.Throws<CliUsageException>(() => options.Ranking.LossLimitFor(Of("Helena", incomingDamage: false))).Message);
        var path = Path.Combine(_folder, "rime-limit.simc");
        File.WriteAllText(path, Of("Rime", incomingDamage: true).Format());
        Assert.Equal(2, Run("--profile", path, "--rank", "droptimizer", "--loss-limit", "5"));
    }

    [Fact]
    public void A_Dungeon_Or_Item_The_Hero_Does_Not_Have_Is_A_Usage_Error()
    {
        var sim = Options("").Read(WithBag().Format());
        Assert.Contains("5807 Weaver's Pride", Assert.Throws<CliUsageException>(() => Options("--rank best-in-bag --leave-out 1").Ranking!.PicksFor(sim)).Message);
        var path = Path.Combine(_folder, "rime.simc");
        File.WriteAllText(path, sim.Format());
        Assert.Equal(2, Run("--profile", path, "--rank", "best-in-bag", "--leave-out", "1"));
        if (RunRewards.DungeonLevelTypes.Keys.Except(GearItem.DungeonsOf("Rime")).FirstOrDefault() is { } other)
            Assert.Contains(other, Assert.Throws<CliUsageException>(() => (Options("--rank droptimizer").Ranking! with { From = [other] }).DungeonsFor("Rime")).Message);
    }

    [Fact]
    public void Each_Ranking_Has_The_Total_Of_Its_Card()
    {
        var options = Options("--rank droptimizer --from Stormwatch --threads 4 --duration 60");
        var sim = options.Read(RankingFixture.Profile("Rime").Format());
        var page = PageOf(sim);
        page.LeftOutDungeons.Clear();
        page.LeftOutDungeons.UnionWith(page.DropDungeons.Except(["Stormwatch"]));

        Assert.Equal(page.TotalOf(RankingKind.Droptimizer, CandidateLimits.Desktop), options.Ranking!.TotalFor(sim));
        Assert.Equal(page.TotalOf(RankingKind.Customizations, CandidateLimits.Desktop), Options("--rank customizations").Ranking!.TotalFor(sim));
        Assert.Null(Options("--rank best-in-bag").Ranking!.TotalFor(sim));
        var withBag = Options("--rank best-in-bag").Read(WithBag().Format());
        Assert.Equal(PageOf(withBag).TotalOf(RankingKind.BestInBag, CandidateLimits.Desktop), Options("--rank best-in-bag").Ranking!.TotalFor(withBag));
    }

    [Fact]
    public void The_Lines_Of_A_Total_Have_The_Warning_And_The_Note_Of_The_Page()
    {
        Assert.Equal(["61 items to rank."], RankingOptions.LinesOf(new RankingTotal(RankingKind.Droptimizer, 61, 18_000)));
        Assert.Collection(RankingOptions.LinesOf(new RankingTotal(RankingKind.BestInBag, 300_001, 18_000)),
            line => Assert.Equal("300,001 combinations to rank.", line),
            line => Assert.StartsWith("300,001 combinations take long to sim.", line),
            line => Assert.StartsWith("Above 18,000 combinations", line));
        Assert.Empty(RankingOptions.LinesOf(new RankingTotal(RankingKind.BestInBag, 10_000_001, 18_000)));
    }

    [Fact]
    public void An_Empty_Bag_Exits_With_1()
    {
        var path = Path.Combine(_folder, "rime.simc");
        File.WriteAllText(path, RankingFixture.Profile("Rime").Format());
        Assert.Equal(1, Run("--profile", path, "--rank", "best-in-bag"));
    }

    [Fact]
    public async Task The_Text_And_The_Page_Have_The_Dungeons_In_The_Pages_Order_And_Every_Row()
    {
        var options = Options("--rank droptimizer --from Stormwatch --from Wyrmheart --iterations 2 --duration 10");
        var ranked = await options.Ranking!.RunAsync(new RankingEngine { ScoreOf = Score }, options.Read(RankingFixture.Profile("Rime").Format()));
        var view = new RankingView(ranked.Ranking, ranked.Base.Build, CultureInfo.InvariantCulture);

        var text = RankingSummary.Format(ranked);
        Assert.True(text.IndexOf("Stormwatch", StringComparison.Ordinal) < text.IndexOf("Wyrmheart", StringComparison.Ordinal));
        Assert.Contains("not at Eternal 7", text);
        Assert.All(view.Lines, l => Assert.Contains(l.Row.Label, text));
        Assert.Contains($"Ties with the best: {view.Ties}", text);

        var page = RankingReportWriter.Render(ranked, GamePatch.Current, new DateTime(2026, 12, 26, 0, 0, 0, DateTimeKind.Utc));
        Assert.Equal(view.Groups(RankingGrouping.Dungeon).Sum(g => g.Lines.Count), Regex.Count(page, "<tr data-candidate="));
        Assert.Equal(ranked.Ranking.Result.Results.Count, Regex.Count(page, "data-report=\"(base|\\d+)\""));
        Assert.Contains("not at Eternal 7", page);
    }

    [Fact]
    public void Progress_Has_The_Stage_The_Finished_Candidates_And_The_Time()
    {
        var writer = new StringWriter();
        new ProgressLine(writer).Report(new RankingProgress(RankingStep.Candidates, RankPrecisions.All, 0.5, RankPrecision.Medium, 0.735, CandidatesDone: 30, Candidates: 1042));
        Assert.Contains("Stage 2, Medium precision: 30 of 1,042 candidates, 73%, 0:00:00", writer.ToString());
    }
}
