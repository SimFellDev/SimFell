using System.Text.Json;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Dungeons;
using FellowshipSim.Engine;
using FellowshipSim.Engine.Balance;
using FellowshipSim.Logs;

namespace FellowshipSim.Tests;

public class BalanceRunTests
{
    private static readonly JsonSerializerOptions Web = JsonSerializerOptions.Web;
    private static readonly BalanceSettings Settings = new(Iterations: 2, FirstSeed: 3, DegreeOfParallelism: 1);
    private readonly LocalSimEngine _engine = new();

    private static IReadOnlyList<BalanceRow> OneRowOfEachRole =>
        [.. BalanceFixture.Report.Rows.GroupBy(r => r.Role).Select(g => g.First())];

    private static BalancePlan PlanOf(IReadOnlyList<BalanceRow> rows) => new(Settings, [.. rows.Select(BalanceFixture.EntryOf)]);

    [Fact]
    public async Task A_Run_Has_A_Row_For_Each_Entry_With_Hps_On_Tanks_And_Healers_And_Dtps_On_Tanks()
    {
        var fixtureRows = OneRowOfEachRole;
        Assert.Equal(3, fixtureRows.Count);
        var plan = PlanOf(fixtureRows);
        var progress = new Collected();

        var report = await BalanceRun.RunAsync(_engine, plan, progress);

        Assert.Equal(GamePatch.Current, report.Patch);
        Assert.Equal(DateTimeKind.Utc, report.CreatedAt.Kind);
        Assert.Equal(DefaultDungeons.Default.Format(), report.Dungeon.Format());
        Assert.Equal(Settings, report.Settings);
        Assert.Equal(plan.Entries.Select((e, i) => new BalanceProgress(e.Hero, i, plan.Entries.Count)), progress.Reports);
        Assert.Equal(plan.Entries.Count, report.Rows.Count);
        for (int i = 0; i < report.Rows.Count; i++)
        {
            var row = report.Rows[i];
            var expected = fixtureRows[i];
            Assert.Equal(expected.Hero, row.Hero);
            Assert.Equal(expected.Role, row.Role);
            Assert.Equal(expected.Color, row.Color);
            Assert.Equal(expected.Portrait, row.Portrait);
            Assert.Equal(expected.ProfileName, row.ProfileName);
            Assert.Equal(plan.SimProfileOf(plan.Entries[i]).Format(), row.Profile);
            Assert.Equal(2, row.Iterations);
            Assert.True(row.Dps > 0);
            Assert.True(row.DpsMargin >= 0);
            Assert.Equal(row.Role is Role.Tank or Role.Healer, row.Hps != null);
            Assert.Equal(row.Role is Role.Tank, row.Dtps != null);
        }
    }

    [Fact]
    public async Task Two_Runs_Of_One_Seed_Have_Equal_Reports()
    {
        var plan = PlanOf(OneRowOfEachRole);

        var first = await BalanceRun.RunAsync(_engine, plan);
        var second = await BalanceRun.RunAsync(_engine, plan);

        Assert.Equal(first.Rows, second.Rows);
        Assert.Equal(JsonSerializer.Serialize(first with { CreatedAt = default }, Web), JsonSerializer.Serialize(second with { CreatedAt = default }, Web));
    }

    [Theory]
    [InlineData("Elarion")]
    [InlineData("Helena")]
    public async Task A_Sim_Of_A_Rows_Profile_Text_Has_The_Rows_Numbers(string hero)
    {
        var builtIn = BalancePlan.For(Settings);
        var plan = builtIn with { Entries = [builtIn.Entries.Single(e => e.Hero == hero)] };

        var row = Assert.Single((await BalanceRun.RunAsync(_engine, plan)).Rows);
        var sim = SimProfile.Parse(row.Profile);
        var result = await _engine.SimulateAsync(sim.Profile, sim.Settings, null);

        Assert.Equal(row.Dps, result.MeanDps);
        if (row.Hps != null) Assert.Equal(row.Hps, result.MeanHps);
        if (row.Dtps != null) Assert.Equal(row.Dtps, result.MeanDtps);
    }

    [Fact]
    public void A_Balance_Report_Reads_Back_From_Its_Json()
    {
        var report = BalanceFixture.Report;
        Assert.NotEmpty(report.Rows);

        string json = JsonSerializer.Serialize(report, Web);
        Assert.Equal(json, JsonSerializer.Serialize(JsonSerializer.Deserialize<BalanceReport>(json, Web), Web));
        Assert.Equal(report.Rows, JsonSerializer.Deserialize<BalanceReport>(json, Web)!.Rows);
    }

    [Fact]
    public async Task A_Cancelled_Run_Throws_OperationCanceledException()
    {
        using var cancel = new CancellationTokenSource();
        await cancel.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => BalanceRun.RunAsync(_engine, PlanOf(OneRowOfEachRole), ct: cancel.Token));
    }

    private sealed class Collected : IProgress<BalanceProgress>
    {
        public List<BalanceProgress> Reports { get; } = [];

        public void Report(BalanceProgress value)
        {
            lock (Reports) Reports.Add(value);
        }
    }
}
