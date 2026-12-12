using System.Globalization;
using System.Text.Json;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Engine;
using FellowshipSim.Engine;
using FellowshipSim.Tests.Functional;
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
        };

        var summary = SavedSimSummary.Of(Saved(result));

        Assert.Equal(2231.5, summary.MeanExternalHealingRequired);
        Assert.Equal(2231.5, summary.MeanDtps);
        Assert.Equal(840.0, summary.MeanHps);
        Assert.Equal(0.25, summary.DeathsAFight);
        Assert.Equal(5000, summary.MeanDps);
        Assert.Equal(string.Join(" · ", $"{2231.5:N0} external healing required", $"{2231.5:N0} DTPS", "840 HPS", "0.25 deaths a fight"), summary.Values);
        Assert.Equal(summary.Values, RecentResult.Of(summary).Values);
        Assert.Equal($"{5000:N0} DPS", RecentResult.Of(summary).Value);
    }

    [Fact]
    public void A_Result_With_Some_Values_Lists_Only_Those()
    {
        var summary = SavedSimSummary.Of(Saved(Result() with { MeanDtps = 1000, Deaths = new DeathsReport(0, 0, null, 0, []) }));

        Assert.Null(summary.MeanExternalHealingRequired);
        Assert.Null(summary.MeanHps);
        Assert.Equal($"{1000:N0} DTPS · 0 deaths a fight", summary.Values);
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

    [Fact]
    public void A_Scripted_Fights_Result_Has_The_Values_Its_Page_Shows()
    {
        var result = SimResult.From(ScriptedFight());

        Assert.NotNull(result.MeanDtps);
        Assert.NotNull(result.MeanHps);
        Assert.NotNull(result.Deaths);
        Assert.NotEmpty(result.DamageTaken!);
        Assert.NotEmpty(result.Healing!);
        Assert.NotEmpty(result.PartyDamageTaken!.ByMember);
        Assert.NotNull(result.HealthTimeline);
        Assert.NotEmpty(result.HitsTaken!);
        Assert.NotEmpty(result.Heals!);

        var summary = SavedSimSummary.Of(Saved(result));
        Assert.Equal(result.MeanDtps, summary.MeanDtps);
        Assert.Equal(result.Deaths!.Deaths, summary.DeathsAFight);
        Assert.NotNull(summary.Values);

        if (Environment.GetEnvironmentVariable("WP12_SAVE_DIR") is { Length: > 0 } folder)
        {
            Directory.CreateDirectory(folder);
            File.WriteAllText(Path.Combine(folder, "scripted-healer.result.json"), JsonSerializer.Serialize(result, Web));
        }
    }

    private static MonteCarloResult ScriptedFight()
    {
        var options = new FightOptions
        {
            Party = [new PartyMemberSpec("Tanky", Role.Tank, "Helena", 600, 0), new PartyMemberSpec("Healy", Role.Healer, "Vigour", 500, 0)],
        };
        return IncomingFights.Simulator((ctx, heal, hits) =>
        {
            var party = ctx.Party;
            for (var i = 1; i < 30; i++)
            {
                var second = i * 2;
                ctx.Schedule(SimTime.FromSeconds(second), c =>
                {
                    foreach (var member in party) IncomingFights.Hit(c, member, 11, "Strike", 600 + 40 * (second % 7));
                });
                if (second % 6 == 0)
                {
                    ctx.Schedule(SimTime.FromSeconds(second + 0.2), c =>
                    {
                        IncomingFights.Hit(c, party[0], 12, "Blast", 1500);
                        IncomingFights.Hit(c, party[1], 12, "Blast", 1500);
                    });
                }
                if (second % 5 == 0) ctx.Schedule(SimTime.FromSeconds(second + 0.4), c => heal.HealAmount(c, c.HeroMember, 900));
                if (second % 15 == 0) ctx.Schedule(SimTime.FromSeconds(second + 0.1), c => c.ApplyAbsorb(c.HeroMember, c.Player, 77, 400, 8, 1.0, heal));
            }
            ctx.Schedule(SimTime.FromSeconds(40.5), c => IncomingFights.Hit(c, party[2], 13, "Wipe", 1_000_000));
        }).Run(SimTime.FromSeconds(60), iterations: 1, degreeOfParallelism: 1, rollTypicalFight: true, fight: options);
    }

    public void Dispose()
    {
        if (Directory.Exists(_data)) Directory.Delete(_data, recursive: true);
    }
}
