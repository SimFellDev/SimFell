using System.Globalization;
using System.Text.Json;
using FellowshipSim.Cli;
using FellowshipSim.Core.Customization;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Import;
using FellowshipSim.Engine;
using FellowshipSim.Engine.Ranking;

namespace FellowshipSim.Tests;

public class RankFocusTests
{
    private const int DamageTaken = 5000;

    private static readonly RankFocus Dealer = new(RankMeasure.Dps);

    private readonly record struct Means(double Dps, double Survival);

    private readonly record struct Gains(int Id, double Dps, double Survival, double Balance);

    private static RankChunk Chunk(int chunk, Means means, double damageTaken = DamageTaken)
    {
        var fights = Enumerable.Range(chunk * RankSims.ChunkFights, RankSims.ChunkFights).ToList();
        double Spread(int fight) => fight % 2 == 0 ? 0.1 : -0.1;
        return new RankChunk([.. fights.Select(f => means.Dps * (1 + Spread(f)))], [.. fights.Select(f => (float)(means.Survival * (1 + Spread(f))))],
            UnmitigatedDamage: damageTaken * 100, DamageTaken: damageTaken * 100, Seconds: 100);
    }

    private static RankRequest Request(RankFocus focus, int candidates, params RankStage[] stages) =>
        new(RankingFixture.Profile(focus.Survival == RankMeasure.Ehrps ? "Helena" : "Sylvie"), new SimSettings(10, 60),
            [.. Enumerable.Range(1, candidates).Select(i => new RankCandidate(i, new BuildChange()))],
            new RankOptions(stages.Length > 0 ? stages : [new RankStage(0, 100, int.MaxValue)], focus, FullResults: 0));

    private static async Task<RankResult> RankAsync(RankFocus focus, params Means[] means)
    {
        var run = new RankRun(Request(focus, means.Length - 1));
        while (run.Take(1) is { Count: > 0 } batch)
            run.Add([.. batch.Select(w => new RankWorkResult(w.Index, w.FirstChunk, [.. Enumerable.Range(w.FirstChunk, w.Chunks).Select(c => Chunk(c, means[w.Index]))]))]);
        run.EndStage();
        var full = await SimResultAsync();
        return await run.FinishAsync((_, _, _) => Task.FromResult(full), null);
    }

    private static async Task<SimResult> SimResultAsync() => JsonSerializer.Deserialize<SimResult>(
        await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, "Fixtures", "main_sim_result.json")), JsonSerializerOptions.Web)!;

    private static RankingView ViewOf(RankFocus focus, RankResult result)
    {
        var profile = RankingFixture.Profile(focus.Survival == RankMeasure.Ehrps ? "Helena" : "Sylvie");
        var saved = SavedRanking.Of(RankingKind.Droptimizer, focus, result,
            [.. result.Rows.Select(r => new SavedRankingRow(r.CandidateId!.Value, $"row {r.CandidateId}", "", new BuildChange(), []))], new SimSettings(10, 60), []);
        var opened = JsonSerializer.Deserialize<SavedRanking>(JsonSerializer.Serialize(saved, JsonSerializerOptions.Web), JsonSerializerOptions.Web)!;
        return new RankingView(opened, profile.Build, CultureInfo.InvariantCulture);
    }

    [Theory]
    [InlineData(RankMeasure.Dps, new[] { 1, 3, 2 }, "+8.00%")]
    [InlineData(RankMeasure.Hps, new[] { 2, 3, 1 }, "+9.00%")]
    [InlineData(RankMeasure.Balance, new[] { 3, 2, 1 }, "+4.50%")]
    public async Task A_Healers_Order_Follows_The_Focus_And_Each_Row_Has_Both_Gains(RankMeasure measure, int[] order, string best)
    {
        RankFocus focus = new(measure, RankMeasure.Hps);
        var result = await RankAsync(focus, new(1000, 2000), new(1080, 1900), new(980, 2180), new(1040, 2100));
        var view = ViewOf(focus, result);
        Assert.Equal(order.Select(id => (int?)id), result.Rows.Select(r => r.CandidateId));
        Assert.Equal(best, view.GainText(result.Rows[0]));
        Assert.Null(result.BaseDtps);
        foreach (var (id, dps, hps, balance) in new Gains[] { new(1, 8, -5, 1.5), new(2, -2, 9, 3.5), new(3, 4, 5, 4.5) })
        {
            var row = result.Rows.Single(r => r.CandidateId == id);
            Assert.Equal(dps, view.GainOf(row, RankMeasure.Dps)!.Value.Percent, 4);
            Assert.Equal(hps, view.GainOf(row, RankMeasure.Hps)!.Value.Percent, 4);
            Assert.True(view.GainOf(row, RankMeasure.Hps)!.Value.MarginPercent > 0);
            if (measure == RankMeasure.Balance) Assert.Equal(balance, view.GainOf(row, measure)!.Value.Percent, 4);
        }
    }

    [Theory]
    [InlineData(RankMeasure.Dps, new[] { 1, 3, 2 }, "+3.00%")]
    [InlineData(RankMeasure.Ehrps, new[] { 2, 3, 1 }, "+40.00%")]
    [InlineData(RankMeasure.Balance, new[] { 3, 2, 1 }, "+2.00%")]
    public async Task A_Tanks_Balance_Has_The_Fall_Of_Ehrps_As_A_Share_Of_The_Damage_Taken(RankMeasure measure, int[] order, string best)
    {
        RankFocus focus = new(measure, RankMeasure.Ehrps);
        var result = await RankAsync(focus, new(1000, 500), new(1030, 525), new(990, 300), new(1020, 400));
        var view = ViewOf(focus, result);
        Assert.Equal(order.Select(id => (int?)id), result.Rows.Select(r => r.CandidateId));
        Assert.Equal(best, view.GainText(result.Rows[0]));
        Assert.Equal(DamageTaken, result.BaseDtps!.Value, 6);
        foreach (var (id, dps, fall, balance) in new Gains[] { new(1, 3, -5, 1.25), new(2, -1, 40, 1.5), new(3, 2, 20, 2) })
        {
            var row = result.Rows.Single(r => r.CandidateId == id);
            Assert.Equal(dps, view.GainOf(row, RankMeasure.Dps)!.Value.Percent, 4);
            Assert.Equal(fall, view.GainOf(row, RankMeasure.Ehrps)!.Value.Percent, 4);
            if (measure == RankMeasure.Balance) Assert.Equal(balance, view.GainOf(row, measure)!.Value.Percent, 4);
        }
    }

    [Theory]
    [InlineData(1, 10.0)]
    [InlineData(0, 5.0)]
    [InlineData(-1, 0.0)]
    public async Task The_Margin_Of_A_Balance_Score_Has_The_Covariance_Of_A_Fights_Dps_And_Hps(int direction, double deviation)
    {
        RankFocus focus = new(RankMeasure.Balance, RankMeasure.Hps);
        var run = new RankRun(Request(focus, 1));
        double Spread(int fight) => fight % 2 == 0 ? 0.1 : -0.1;
        while (run.Take(1) is { Count: > 0 } batch)
            run.Add([.. batch.Select(w => new RankWorkResult(w.Index, w.FirstChunk, [.. Enumerable.Range(0, w.Chunks).Select(_ => new RankChunk(
                [.. Enumerable.Range(0, RankSims.ChunkFights).Select(f => 1000 * (1 + Spread(f)))],
                [.. Enumerable.Range(0, RankSims.ChunkFights).Select(f => (float)(2000 * (1 + direction * Spread(f))))]))]))]);
        run.EndStage();
        var full = await SimResultAsync();
        var result = await run.FinishAsync((_, _, _) => Task.FromResult(full), null);
        Assert.Equal(1.96 * deviation / Math.Sqrt(99), result.Base.Margin, 4);
        Assert.Equal(1.96 * 10 / Math.Sqrt(99), result.Base.Dps!.Margin / result.Base.Dps.Mean * 100, 4);
        Assert.Equal(result.Base.Margin * Math.Sqrt(2), result.Rows[0].GainMargin!.Value, result.Base.Margin * 0.02);
    }

    [Theory]
    [InlineData(RankMeasure.Ehrps)]
    [InlineData(RankMeasure.Hps)]
    public async Task A_Balance_Ranking_Is_Equal_In_Any_Order_Of_Arrival(RankMeasure survival)
    {
        RankFocus focus = new(RankMeasure.Balance, survival);
        async Task<string> Result(int seed)
        {
            var run = new RankRun(Request(focus, 6, new RankStage(5, 10_000, 4), new RankStage(0.6, 10_000, 9)));
            var random = new Random(seed);
            var pending = new List<RankWork>();
            while (!run.StagesDone)
            {
                while (run.Take(3) is { Count: > 0 } batch) pending.AddRange(batch);
                if (pending.Count == 0)
                {
                    run.EndStage();
                    continue;
                }
                var at = random.Next(pending.Count);
                var work = pending[at];
                pending.RemoveAt(at);
                run.Add([new RankWorkResult(work.Index, work.FirstChunk, [.. Enumerable.Range(work.FirstChunk, work.Chunks).Select(c => Noisy(work.Index, c))])]);
            }
            var full = await SimResultAsync();
            return JsonSerializer.Serialize(await run.FinishAsync((_, _, _) => Task.FromResult(full), null), SimChunks.Json);
        }
        var expected = await Result(1);
        for (var seed = 2; seed < 10; seed++) Assert.Equal(expected, await Result(seed));
    }

    private static RankChunk Noisy(int index, int chunk)
    {
        var random = new Random(index * 1000 + chunk);
        double Next(double mean) => mean * (0.8 + 0.4 * random.NextDouble());
        return new RankChunk([.. Enumerable.Range(0, RankSims.ChunkFights).Select(_ => Next(1000 + index))],
            [.. Enumerable.Range(0, RankSims.ChunkFights).Select(_ => (float)Next(500 - index))], Next(500_000), Next(400_000), 100);
    }

    [Fact]
    public async Task A_Tank_Without_Incoming_Damage_Ranks_By_Dps_Alone()
    {
        var profile = RankingFixture.Profile("Helena");
        var settings = new SimSettings(2, 20, IncomingDamage: false, DegreeOfParallelism: 4);
        var result = await DroptimizerRun.RunAsync(new LocalSimEngine(), profile, settings, DungeonRun.Default, GearItem.DungeonsOf("Helena").Take(1).ToList(),
            new RankOptions([new RankStage(0, 50, 5)], RankFocus.DefaultOf("Helena", settings), 0));
        Assert.Equal(Dealer, result.Focus);
        Assert.Null(result.Result.BaseDtps);
        Assert.True(result.Result.Base.Mean > 0);
        Assert.All(result.Result.Rows, r => Assert.True(r is { Dps: null, Survival: null }));
        Assert.Null(new RankingView(result.ToSaved(), profile.Build, CultureInfo.InvariantCulture).FocusText);
    }

    [Theory]
    [InlineData("Helena", RankMeasure.Dps, RankMeasure.Ehrps)]
    [InlineData("Helena", RankMeasure.Ehrps, RankMeasure.Ehrps)]
    [InlineData("Helena", RankMeasure.Balance, RankMeasure.Ehrps)]
    [InlineData("Sylvie", RankMeasure.Dps, RankMeasure.Hps)]
    [InlineData("Sylvie", RankMeasure.Hps, RankMeasure.Hps)]
    [InlineData("Sylvie", RankMeasure.Balance, RankMeasure.Hps)]
    public async Task Every_Ranking_Uses_The_Focus_In_Each_Of_Its_Requests_And_In_Its_Saved_Form(string hero, RankMeasure measure, RankMeasure survival)
    {
        RankFocus focus = new(measure, survival);
        var settings = new SimSettings(2, 10, DegreeOfParallelism: 2);
        var profile = RankingFixture.Profile(hero);
        CheckBag.Fill(profile.Build, randomTempers: false, armorCounts: true, least: 300, most: 2000);
        var engine = new RankingEngine { ScoreOf = b => 1000 + b.GearTotals().Crit * (focus.Measure == RankMeasure.Ehrps ? -1 : 1) };
        SavedRanking[] rankings =
        [
            (await DroptimizerRun.RunAsync(engine, profile, settings, DungeonRun.Default, GearItem.DungeonsOf(hero).Take(1).ToList(), focus: focus)).ToSaved(),
            (await BestInBagRun.RunAsync(engine, profile, settings, BagPicks.Every, 200, focus: focus)).ToSaved(),
            (await CustomizationRun.RunAsync(engine, profile, settings, new CustomizationOptions(new HashSet<CustomizationKind> { CustomizationKind.Gems }) { MostRounds = 1 }, focus: focus)).ToSaved(),
        ];
        Assert.NotNull(rankings[1].Bag!.Screen);
        Assert.All(engine.Requests, r => Assert.Equal(focus, r.Options.Focus));
        Assert.All(rankings, r => Assert.Equal(focus, JsonSerializer.Deserialize<SavedRanking>(JsonSerializer.Serialize(r, JsonSerializerOptions.Web), JsonSerializerOptions.Web)!.Focus));
        Assert.All(rankings[1].Result.Rows, r => Assert.True(focus.Measure == RankMeasure.Ehrps ? r.Mean <= rankings[1].Result.Rows[^1].Mean : r.Mean >= rankings[1].Result.Rows[^1].Mean));
    }

    [Theory]
    [InlineData(1, "EHRPS", "+10.00%")]
    [InlineData(2, "HPS", "−10.00%")]
    public void A_Ranking_Saved_Before_The_Focus_Opens_With_Its_Measure(int measure, string unit, string gain)
    {
        var ranking = JsonSerializer.Deserialize<SavedRanking>(
            $$"""
            {"kind":0,"measure":{{measure}},"result":{"base":{"candidateId":null,"mean":1000,"margin":2,"fights":100,"lastStage":1},
            "rows":[{"candidateId":4,"mean":900,"margin":2,"fights":100,"lastStage":1,"gainMargin":0.5}],"stages":[],"results":[]},
            "rows":[{"id":4,"label":"x","detail":"","change":{},"dungeons":[]}],"settings":{"iterations":1000},"leftOutRows":0,"notes":[]}
            """, JsonSerializerOptions.Web)!;
        var view = new RankingView(ranking, new CharacterBuild { Hero = "Helena" }, CultureInfo.InvariantCulture);
        var row = Assert.Single(view.Lines).Result;
        Assert.Equal((RankMeasure)measure, ranking.Focus.Measure);
        Assert.Equal(unit, view.Unit);
        Assert.Equal(gain, view.GainText(row));
        Assert.Equal($"1,000 {unit}", view.BaseText);
        Assert.Null(view.GainOf(row, RankMeasure.Dps));
    }

    [Fact]
    public async Task A_Balance_View_Has_Both_Numbers_Of_The_Current_Build()
    {
        RankFocus focus = new(RankMeasure.Balance, RankMeasure.Ehrps);
        var view = ViewOf(focus, await RankAsync(focus, new(1000, 500), new(1030, 450)));
        Assert.Equal("Balance", view.Unit);
        Assert.Equal("1,000 DPS, 500 EHRPS", view.BaseText);
        Assert.Contains("5,000 damage taken a second", view.FocusText);
        var tip = view.VerdictTip(view.Lines[0].Result);
        Assert.Contains("102.00 Balance against 100.00", tip);
        Assert.Contains("DPS gain +3.00%", tip);
        Assert.Contains("EHRPS gain +10.00%", tip);
    }

    [Theory]
    [InlineData("Helena", true, null, RankMeasure.Balance)]
    [InlineData("Helena", true, "dps", RankMeasure.Dps)]
    [InlineData("Helena", true, "Self-Sustain", RankMeasure.Ehrps)]
    [InlineData("Helena", true, "balance", RankMeasure.Balance)]
    [InlineData("Helena", false, null, RankMeasure.Dps)]
    [InlineData("Sylvie", true, null, RankMeasure.Balance)]
    [InlineData("Sylvie", true, "healing", RankMeasure.Hps)]
    [InlineData("Rime", true, null, RankMeasure.Dps)]
    public void The_Focus_Option_Picks_One_Of_The_Heros(string hero, bool incomingDamage, string? option, RankMeasure measure)
    {
        var sim = new SimProfile(RankingFixture.Profile(hero), new SimSettings(10, 60, IncomingDamage: incomingDamage));
        Assert.Equal(measure, Ranking(option).FocusFor(sim).Measure);
    }

    [Theory]
    [InlineData("Helena", true, "healing", "dps, self-sustain, balance")]
    [InlineData("Helena", false, "balance", "dps")]
    [InlineData("Sylvie", true, "self-sustain", "dps, healing, balance")]
    [InlineData("Rime", true, "balance", "dps")]
    public void A_Focus_The_Sim_Does_Not_Have_Is_A_Usage_Error(string hero, bool incomingDamage, string option, string focuses)
    {
        var sim = new SimProfile(RankingFixture.Profile(hero), new SimSettings(10, 60, IncomingDamage: incomingDamage));
        Assert.Contains(focuses, Assert.Throws<CliUsageException>(() => Ranking(option).FocusFor(sim)).Message);
    }

    private static RankingOptions Ranking(string? focus)
    {
        var arguments = $"--profile x.simc --rank droptimizer{(focus == null ? "" : $" --focus {focus}")}".Split(' ');
        var parse = new SimfellCommand().Parse(arguments, SimfellCommand.ParserConfiguration);
        Assert.Empty(parse.Errors);
        return CliOptions.Of(parse).Ranking!;
    }
}
