using System.Globalization;
using System.Text.Json;
using FellowshipSim.Core.Engine;
using FellowshipSim.Engine;
using FellowshipSim.UI.Jobs;
using FellowshipSim.UI.Services;

namespace FellowshipSim.Tests.Services;

public sealed class SavedSimSummaryTests : IDisposable
{
    private static readonly JsonSerializerOptions Web = JsonSerializerOptions.Web;
    private static readonly DateTime Day = new(2026, 11, 20, 0, 0, 0, DateTimeKind.Utc);
    private readonly string _data = Path.Combine(Path.GetTempPath(), $"simfell-summary-{Guid.NewGuid():N}");

    private static SavedSim Saved(SimResult result) => new("s1", "sim", "Helena", "kyzny", "helena=\"x\"", 1, result, Day);

    private static SimResult Result(double dps = 5000) => new(dps, 4000, 6000, 300, new Dictionary<string, double>(), 100, 300);

    [Fact]
    public void A_Result_With_Set_Values_Has_Them_In_Its_Summary()
    {
        var result = Result() with
        {
            MeanExternalHealingRequired = 2231.5,
            MeanDtps = 2231.5,
            MeanHps = 840,
            Deaths = new DeathsReport(0.25, 0.25, 12.5, 0, []),
            Dtps = new DtpsReport(2600, 2231.5, 368.5, 0, 5000, 5000 / 7600.0, 1900, 5000 / 6900.0, 0.9, 0, 331.5),
        };

        var summary = SavedSimSummary.Of(Saved(result));

        Assert.Equal(2231.5, summary.MeanExternalHealingRequired);
        Assert.Equal(2231.5, summary.MeanDtps);
        Assert.Equal(2600.0, summary.Dtps);
        Assert.Equal(1900.0, summary.Ehrps);
        Assert.Equal(840.0, summary.MeanHps);
        Assert.Equal(0.25, summary.DeathsAFight);
        Assert.Equal(5000, summary.MeanDps);
        Assert.Equal(string.Join(" · ", $"{1900:N0} EHRPS", $"{2600:N0} DTPS", "840 HPS", "0.25 deaths a fight"), summary.Values);
        Assert.Equal(summary.Values, RecentResult.Of(summary).Values);
        Assert.Equal($"{5000:N0} DPS", RecentResult.Of(summary).Value);
    }

    [Fact]
    public async Task A_Healers_Summary_Has_The_Partys_Deaths_And_The_Healing_Deficit()
    {
        var healer = Saved(Result() with
        {
            MeanHps = 10_000,
            Deaths = new DeathsReport(4.5, 0.9, 60, 0, []),
            PartyDeaths = new PartyDeathsReport([new MemberDeathsReport("Helena", 5), new MemberDeathsReport("Mara", 1.25)]),
            HealingDeficit = new HealingDeficitReport(900, 400, [new MemberHealingDeficitReport("Helena", 500)], []),
        });

        var summary = SavedSimSummary.Of(healer);

        Assert.Null(summary.Ehrps);
        Assert.Equal(string.Join(" · ", $"{10_000:N0} HPS", $"{4.5} deaths a fight", $"{10.75} party deaths a fight", "900 healing deficit"), summary.Values);
        var store = new DiskBlobStore(_data);
        var visitor = new Visitor("a1b2", OwnsDataFolder: false);
        await store.WriteAsync(visitor.Key("results/s1.json"), JsonSerializer.Serialize(healer, Web));
        Assert.Equal(summary, Assert.Single(await new SimResultLibrary(store).ListAsync(visitor)));
    }

    [Fact]
    public void A_Summary_Has_The_Overrides_Of_Any_Run()
    {
        var overridden = Result() with { Overrides = [new AppliedOverride("override.ability.shield_slam.cooldown", "Shield Slam", "cooldown", 6, 5)] };
        SimRun Run(SimResult result) => new("run", "", "Helena", "Default", "", "", result);

        Assert.False(SavedSimSummary.Of(Saved(Result())).HasOverrides);
        Assert.True(SavedSimSummary.Of(Saved(overridden)).HasOverrides);
        Assert.True(SavedSimSummary.Of(Saved(Result()) with { Runs = [Run(Result()), Run(overridden)] }).HasOverrides);
        Assert.False(SavedSimSummary.Of(Saved(Result()) with { Runs = [Run(Result())] }).HasOverrides);
    }

    [Fact]
    public void A_Result_With_Some_Values_Lists_Only_Those()
    {
        var summary = SavedSimSummary.Of(Saved(Result() with { MeanDtps = 1000, Deaths = new DeathsReport(0, 0, null, 0, []) }));

        Assert.Null(summary.MeanExternalHealingRequired);
        Assert.Null(summary.MeanHps);
        Assert.Equal($"{1000:N0} normal DTPS · 0 deaths a fight", summary.Values);
    }

    [Fact]
    public void A_Summary_Saved_Before_Ehrps_Names_Its_Values_Death_Prevention_Healing_And_Normal_Dtps()
    {
        var summary = new SavedSimSummary("s1", "sim", "Helena", 5000, Day, MeanExternalHealingRequired: 100, MeanDtps: 120);

        Assert.Equal("100 death-prevention healing · 120 normal DTPS", summary.Values);
    }

    [Fact]
    public void A_Result_Of_Main_Has_Its_DPS_Alone()
    {
        var json = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "main_sim_result.json"));
        var summary = SavedSimSummary.Of(Saved(JsonSerializer.Deserialize<SimResult>(json, Web)!));

        Assert.True(summary.MeanDps > 0);
        Assert.Null(summary.MeanExternalHealingRequired);
        Assert.Null(summary.MeanDtps);
        Assert.Null(summary.MeanHps);
        Assert.Null(summary.DeathsAFight);
        Assert.Null(summary.Values);
        Assert.Null(RecentResult.Of(summary).Values);
    }

    [Fact]
    public async Task A_Saved_Sims_Summary_File_Keeps_The_Values_And_Reads_Back_Without_Them_From_Main()
    {
        var store = new DiskBlobStore(_data);
        var library = new SimResultLibrary(store);
        var visitor = new Visitor("a1b2", OwnsDataFolder: false);
        var tank = Saved(Result() with { MeanExternalHealingRequired = 100, MeanDtps = 120, MeanHps = 30, Deaths = new DeathsReport(0.5, 0.5, 9, 0, []) });
        await library.SaveAsync(visitor, tank);

        var listed = Assert.Single(await library.ListAsync(visitor));
        Assert.Equal(SavedSimSummary.Of(tank), listed);
        Assert.DoesNotContain("\"values\"", await store.ReadAsync(visitor.Key("results/s1.summary.json")), StringComparison.OrdinalIgnoreCase);

        await store.WriteAsync(visitor.Key("results/s1.summary.json"),
            $$"""{"id":"s1","title":"sim","hero":"Helena","meanDps":5000,"createdAt":"{{Day.ToString("O", CultureInfo.InvariantCulture)}}","favorite":false}""");
        var fromMain = Assert.Single(await library.ListAsync(visitor));
        Assert.Equal(5000, fromMain.MeanDps);
        Assert.Null(fromMain.Values);
    }

    [Fact]
    public async Task A_Sim_Saved_Before_Summaries_Has_The_Values_Of_Its_Result_In_The_Summary_Written_Now()
    {
        var store = new DiskBlobStore(_data);
        var library = new SimResultLibrary(store);
        var visitor = new Visitor("a1b2", OwnsDataFolder: false);
        var tank = Saved(Result() with { MeanExternalHealingRequired = 100, MeanDtps = 120, MeanHps = 30, Deaths = new DeathsReport(0.5, 0.5, 9, 0, []) });
        await store.WriteAsync(visitor.Key("results/s1.json"), JsonSerializer.Serialize(tank, Web));

        var listed = Assert.Single(await library.ListAsync(visitor));
        Assert.Equal(SavedSimSummary.Of(tank), listed);
    }

    public void Dispose()
    {
        if (Directory.Exists(_data)) Directory.Delete(_data, recursive: true);
    }
}
