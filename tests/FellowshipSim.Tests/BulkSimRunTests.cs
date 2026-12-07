using System.Text.Json;
using FellowshipSim.Core.Domain;
using FellowshipSim.Engine;
using FellowshipSim.Engine.BulkSim;
using FellowshipSim.Logs;

namespace FellowshipSim.Tests;

public class BulkSimRunTests
{
    private static readonly JsonSerializerOptions Web = JsonSerializerOptions.Web;
    private const string Lines = "iterations=2\nseed=3\nthreads=1\n";
    private readonly LocalSimEngine _engine = new();

    private static IReadOnlyList<BulkSimRow> OneRowOfEachRole =>
        [.. BulkSimFixture.Report.Rows.GroupBy(r => r.Role).Select(g => g.First())];

    private static IReadOnlyList<BulkSimEntry> EntriesOf(IReadOnlyList<BulkSimRow> rows) => [.. rows.Select(r => BulkSimFixture.EntryOf(r, Lines))];

    [Fact]
    public async Task A_Run_Has_A_Row_For_Each_Entry_With_Hps_On_Tanks_And_Healers_And_Dtps_On_Tanks()
    {
        var fixtureRows = OneRowOfEachRole;
        Assert.Equal(3, fixtureRows.Count);
        var entries = EntriesOf(fixtureRows);
        var progress = new Collected();

        var report = await BulkSimRun.RunAsync(_engine, entries, progress);

        Assert.Equal(GamePatch.Current, report.Patch);
        Assert.Equal(DateTimeKind.Utc, report.CreatedAt.Kind);
        Assert.Equal(entries.Select((e, i) => new BulkSimProgress(SimProfile.Parse(e.Profile).Profile.Build.Name, i, entries.Count)), progress.Reports);
        Assert.Equal(entries.Count, report.Rows.Count);
        for (int i = 0; i < report.Rows.Count; i++)
        {
            var row = report.Rows[i];
            var expected = fixtureRows[i];
            Assert.Equal(expected.Hero, row.Hero);
            Assert.Equal(expected.Role, row.Role);
            Assert.Equal(expected.Color, row.Color);
            Assert.Equal(expected.Portrait, row.Portrait);
            Assert.Equal(SimProfile.Parse(expected.Profile).Profile.Build.Name, row.ProfileName);
            Assert.Equal(entries[i].Profile, row.Profile);
            Assert.Equal(2, row.Iterations);
            Assert.True(row.Dps > 0);
            Assert.True(row.DpsMargin >= 0);
            Assert.Equal(row.Role is Role.Tank or Role.Healer, row.Hps != null);
            Assert.Equal(row.Role is Role.Tank, row.Dtps != null);
        }
    }

    [Fact]
    public async Task Two_Entries_Of_One_Hero_Are_Two_Rows_In_The_Entries_Order()
    {
        var row = BulkSimFixture.Report.Rows.First(r => r.Role == Role.Dps);
        var entries = new[] { BulkSimFixture.EntryOf(row, Lines), BulkSimFixture.EntryOf(row, Lines + "seed=4\n") };

        var report = await BulkSimRun.RunAsync(_engine, entries);

        Assert.Equal(entries.Select(e => e.Profile), report.Rows.Select(r => r.Profile));
        Assert.All(report.Rows, r => Assert.Equal(row.Hero, r.Hero));
        Assert.NotEqual(report.Rows[0].Dps, report.Rows[1].Dps);
    }

    [Fact]
    public async Task Two_Runs_Of_One_Seed_Have_Equal_Reports()
    {
        var entries = EntriesOf(OneRowOfEachRole);

        var first = await BulkSimRun.RunAsync(_engine, entries);
        var second = await BulkSimRun.RunAsync(_engine, entries);

        Assert.Equal(first.Rows, second.Rows);
        Assert.Equal(JsonSerializer.Serialize(first with { CreatedAt = default }, Web), JsonSerializer.Serialize(second with { CreatedAt = default }, Web));
    }

    [Fact]
    public async Task A_Sim_Of_A_Rows_Profile_Text_Has_The_Rows_Numbers()
    {
        var report = await BulkSimRun.RunAsync(_engine, EntriesOf(OneRowOfEachRole));

        foreach (var row in report.Rows)
        {
            var sim = SimProfile.Parse(row.Profile);
            var result = await _engine.SimulateAsync(sim.Profile, sim.Settings, null);

            Assert.Equal(row.Dps, result.MeanDps);
            Assert.Equal(row.Iterations, result.Iterations);
            if (row.Hps != null) Assert.Equal(row.Hps, result.MeanHps);
            if (row.Dtps != null) Assert.Equal(row.Dtps, result.MeanDtps);
        }
    }

    [Fact]
    public async Task A_Profile_With_A_Problem_Ends_The_Run_Before_Its_First_Sim()
    {
        var entries = EntriesOf(OneRowOfEachRole).Append(new BulkSimEntry("iterations=many")).ToList();
        var progress = new Collected();

        await Assert.ThrowsAsync<SimEngineException>(() => BulkSimRun.RunAsync(_engine, entries, progress));

        Assert.Empty(progress.Reports);
    }

    [Fact]
    public void A_Report_Reads_Back_From_Its_Json()
    {
        var report = BulkSimFixture.Report;
        Assert.NotEmpty(report.Rows);

        string json = JsonSerializer.Serialize(report, Web);
        Assert.Equal(json, JsonSerializer.Serialize(JsonSerializer.Deserialize<BulkSimReport>(json, Web), Web));
        Assert.Equal(report.Rows, JsonSerializer.Deserialize<BulkSimReport>(json, Web)!.Rows);
    }

    [Fact]
    public async Task A_Cancelled_Run_Throws_OperationCanceledException()
    {
        using var cancel = new CancellationTokenSource();
        await cancel.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => BulkSimRun.RunAsync(_engine, EntriesOf(OneRowOfEachRole), ct: cancel.Token));
    }

    private sealed class Collected : IProgress<BulkSimProgress>
    {
        public List<BulkSimProgress> Reports { get; } = [];

        public void Report(BulkSimProgress value)
        {
            lock (Reports) Reports.Add(value);
        }
    }
}
