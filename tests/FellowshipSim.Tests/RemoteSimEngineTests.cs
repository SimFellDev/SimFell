using System.Net;
using System.Text;
using System.Text.Json;
using FellowshipSim.Core.Customization;
using FellowshipSim.Core.Import;
using FellowshipSim.Engine;
using FellowshipSim.Engine.Ranking;
using FellowshipSim.EngineServer;
using FellowshipSim.Service.Services;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;

namespace FellowshipSim.Tests;

public sealed class RemoteSimEngineTests : IAsyncLifetime
{
    private const string Key = "remote-sim-engine-tests";

    private const string Profile = """
        rime="sww"
        primary_stat=300
        crit=30%
        haste=24%
        expertise=0%
        spirit=0%
        talents=avalanche/coalescing_frost/cold_shower/chilling_finesse/cascading_blitz/bursting_swallows/soulfrost_torrent/supreme_torrent/wisdom_of_the_north
        weapon=ashas_chronoshift_spire

        actions+=/chronoshift,if=cooldown.ice_blitz.remains>10
        actions+=/ice_blitz
        actions+=/winters_blessing,if=buff.ice_blitz.up|cooldown.ice_blitz.remains>20
        actions+=/bursting_ice,target_if=min:debuff.bursting_ice.remains,if=debuff.bursting_ice.remains<2
        actions+=/freezing_torrent
        actions+=/frost_bolt
        """;

    private readonly WebApplication _server = EngineApp.Build([$"--EngineKey={Key}"], b => b.WebHost.UseTestServer());
    private readonly LocalSimEngine _local = new();
    private RemoteSimEngine _engine = null!;

    public async Task InitializeAsync()
    {
        await _server.StartAsync();
        _engine = Remote(Key);
    }

    public async Task DisposeAsync() => await _server.DisposeAsync();

    [Fact]
    public async Task Heroes_Are_The_Engines_Heroes()
    {
        Assert.Equal(await _local.GetHeroesAsync(), await _engine.GetHeroesAsync());
    }

    [Fact]
    public async Task A_Vocabulary_Is_The_Engines_And_No_Hero_Is_Null()
    {
        Assert.Equal(Json(await _local.GetVocabularyAsync("Rime")), Json(await _engine.GetVocabularyAsync("Rime")));
        Assert.Null(await _engine.GetVocabularyAsync("Nobody"));
    }

    [Fact]
    public async Task An_Expression_Check_Is_The_Engines_And_No_Hero_Is_Null()
    {
        const string text = "buff.ice_blitz.up&cooldown.ice_blitz.remains>10";
        Assert.Equal(Json(await _local.CheckExpressionAsync("Rime", text)), Json(await _engine.CheckExpressionAsync("Rime", text)));
        Assert.Null(await _engine.CheckExpressionAsync("Nobody", "1"));
    }

    [Fact]
    public async Task An_Action_List_Check_Is_The_Engines_And_No_Hero_Is_Null()
    {
        const string text = "# opener\nactions+=/frost_bolt,if=buff.ice_blitz.up\nactions+=/nothing,if=(";
        Assert.Equal(Json(await _local.CheckActionListAsync("Rime", text)), Json(await _engine.CheckActionListAsync("Rime", text)));
        Assert.Null(await _engine.CheckActionListAsync("Nobody", "actions+=/frost_bolt"));
    }

    [Fact]
    public async Task Parsed_Actions_And_Written_Text_Are_The_Engines()
    {
        var actionList = SimcProfile.Parse(Profile).ActionList;
        var actions = await _engine.ParseActionListAsync(actionList);
        Assert.Equal(Json(await _local.ParseActionListAsync(actionList)), Json(actions));
        Assert.Equal(Json(await _local.WriteActionListAsync(actions.Actions)), Json(await _engine.WriteActionListAsync(actions.Actions)));
    }

    [Fact]
    public async Task Text_Outside_The_Grammar_Is_Refused()
    {
        await Assert.ThrowsAsync<SimEngineException>(() => _engine.ParseActionListAsync("actions+=/frost_bolt,if=(("));
    }

    [Fact]
    public async Task A_Review_Of_A_Player_Missing_From_The_Fight_Is_Refused()
    {
        using var fight = new MemoryStream("""{"fight":{"id":7}}"""u8.ToArray());
        var exception = await Assert.ThrowsAsync<SimEngineException>(() => _engine.ReviewAsync(fight, 1));
        Assert.Contains("Player 1", exception.Message);
    }

    [Fact]
    public async Task An_Import_Is_The_Engines_And_A_Fight_It_Cannot_Read_Has_Its_Problem()
    {
        var profile = SimcProfile.Parse(Profile);
        var settings = new SimSettings(5, 60, Seed: 1);
        using var empty = new MemoryStream("{}"u8.ToArray());
        var problem = await _engine.ImportFightAsync(empty, 1, profile, settings);
        Assert.Null(problem.Text);
        Assert.Equal(Json(await _local.ImportFightAsync("{}"u8.ToArray(), 1, profile, settings)), Json(problem));

        var path = Path.Combine(TestPaths.RepositoryRoot, "data", "fights", "HMmdAvYRP4fTXnk8_fight18.raw.json");
        if (!File.Exists(path)) return;
        await using var fight = File.OpenRead(path);
        var imported = await _engine.ImportFightAsync(fight, 107, profile, settings);
        Assert.NotNull(imported.Text);
        Assert.Equal(Json(await _local.ImportFightAsync(await File.ReadAllBytesAsync(path), 107, profile, settings)), Json(imported));
    }

    [Fact]
    public async Task An_Import_With_No_Fight_Is_Refused()
    {
        using var http = _server.GetTestServer().CreateClient();
        http.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", Key);
        var content = new MultipartFormDataContent
        {
            { new StringContent(JsonSerializer.Serialize(new SimRequest(SimcProfile.Parse(Profile), new SimSettings(5, 60, Seed: 1)), JsonSerializerOptions.Web)), "request" },
        };
        using var response = await http.PostAsync("imports?playerId=1", content);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("needs a fight", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task A_Sim_Has_The_Engines_Result_And_Its_Progress()
    {
        var profile = SimcProfile.Parse(Profile);
        var settings = new SimSettings(Iterations: 20, DurationSeconds: 60, TargetCount: 2, DegreeOfParallelism: 1, Seed: 1);
        var progress = new Collected();

        var result = await _engine.SimulateAsync(profile, settings, progress);

        Assert.Equal(Json(await _local.SimulateAsync(profile, settings)), Json(result));

        var unseeded = await _engine.SimulateAsync(profile, settings with { Seed = null });
        Assert.NotEqual(result.MeanDps, unseeded.MeanDps);
        Assert.Equal(Json(await _local.SimulateAsync(profile, settings with { Seed = unseeded.Seeds!.Value.Run })), Json(unseeded));
        Assert.Equal(new SimProgress(20, 20), progress.Reports[^1]);
    }

    [Fact]
    public async Task A_Ranking_Has_The_Engines_Result_And_Its_Progress()
    {
        var request = RankingFixture.Request("Rime", candidates: 6);
        var progress = new CollectedRanking();

        var result = await _engine.RankAsync(request, progress);

        Assert.Equal(Json(await _local.RankAsync(request)), Json(result));
        var last = progress.Reports[^1];
        Assert.Equal(new RankProgress(4, 3, last.FightsExpected, last.FightsExpected, last.CandidatesDone, last.Candidates), last);
    }

    [Fact]
    public async Task A_Rankings_Refused_Candidate_Is_Named()
    {
        var request = RankingFixture.Request("Rime", candidates: 1) with
        {
            Candidates = [new(77, new BuildChange(Modifiers: [new(new(ModifierKind.Aspect, 31), -100)]))],
        };
        var exception = await Assert.ThrowsAsync<SimEngineException>(() => _engine.RankAsync(request));
        Assert.StartsWith("Candidate 77: ", exception.Message);
        await Assert.ThrowsAsync<SimEngineException>(() => _engine.RankAsync(request with { Settings = request.Settings with { Iterations = 0 } }));
    }

    [Fact]
    public async Task A_Cancelled_Ranking_Throws_OperationCanceledException()
    {
        using var cancel = new CancellationTokenSource();
        var progress = new CollectedRanking(cancel.Cancel);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            _engine.RankAsync(RankingFixture.Request("Rime", candidates: 2000), progress, cancel.Token));
    }

    [Fact]
    public async Task A_Ranking_Of_20_000_Candidates_Reaches_The_Engine_Over_Kestrel()
    {
        await using var server = EngineApp.Build([$"--EngineKey={Key}", "--urls=http://127.0.0.1:0"]);
        await server.StartAsync();
        using var http = new HttpClient { BaseAddress = new Uri(server.Urls.First()) };
        var request = RankingFixture.Request("Rime", candidates: 20_000);
        request = request with { Base = request.Base with { ActionList = "actions+=/not_an_ability\n" } };
        var exception = await Assert.ThrowsAsync<SimEngineException>(() => Remote(http, Key).RankAsync(request));
        Assert.Contains("not_an_ability", exception.Message);
    }

    [Fact]
    public async Task A_Sim_With_No_Fights_Is_Refused()
    {
        await Assert.ThrowsAsync<SimEngineException>(() => _engine.SimulateAsync(SimcProfile.Parse(Profile), new SimSettings(0, 60, Seed: 1)));
    }

    [Fact]
    public async Task An_Action_List_Naming_No_Ability_Of_The_Hero_Is_Refused()
    {
        var profile = SimcProfile.Parse(Profile) with { ActionList = "actions+=/not_an_ability\n" };
        var exception = await Assert.ThrowsAsync<SimEngineException>(() => _engine.SimulateAsync(profile, new SimSettings(1, 10, Seed: 1)));
        Assert.Contains("not_an_ability", exception.Message);
        exception = await Assert.ThrowsAsync<SimEngineException>(() => _engine.TraceFightAsync(profile, new SimSettings(1, 10, Seed: 1)));
        Assert.Contains("not_an_ability", exception.Message);
    }

    [Fact]
    public async Task A_Traced_Fight_Is_The_Engines()
    {
        var settings = new SimSettings(Iterations: 1, DurationSeconds: 30, TargetCount: 2, Seed: 1);
        var local = await _local.TraceFightAsync(SimcProfile.Parse(Profile), settings);
        var remote = await _engine.TraceFightAsync(SimcProfile.Parse(Profile), settings);

        Assert.Equal(JsonSerializer.Serialize(local, SimChunks.Json), JsonSerializer.Serialize(remote, SimChunks.Json));
    }

    [Fact]
    public async Task A_Cancelled_Sim_Throws_OperationCanceledException()
    {
        using var cancel = new CancellationTokenSource();
        var progress = new Collected(cancel.Cancel);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            _engine.SimulateAsync(SimcProfile.Parse(Profile), new SimSettings(100_000, 60, DegreeOfParallelism: 2, Seed: 1), progress, cancel.Token));
    }

    [Fact]
    public async Task A_Request_Without_The_Key_Is_Refused()
    {
        var exception = await Assert.ThrowsAsync<HttpRequestException>(() => Remote("not-the-key").GetHeroesAsync());
        Assert.Equal(HttpStatusCode.Unauthorized, exception.StatusCode);
    }

    private RemoteSimEngine Remote(string key)
    {
        var http = _server.GetTestServer().CreateClient();
        http.Timeout = Timeout.InfiniteTimeSpan;
        return Remote(http, key);
    }

    private static RemoteSimEngine Remote(HttpClient http, string key)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["EngineKey"] = key }).Build();
        return new RemoteSimEngine(http, configuration);
    }

    private static string Json<T>(T value) => JsonSerializer.Serialize(value, JsonSerializerOptions.Web);

    private sealed class CollectedRanking(Action? onReport = null) : IProgress<RankProgress>
    {
        public List<RankProgress> Reports { get; } = [];

        public void Report(RankProgress value)
        {
            Reports.Add(value);
            onReport?.Invoke();
        }
    }

    private sealed class Collected(Action? onReport = null) : IProgress<SimProgress>
    {
        public List<SimProgress> Reports { get; } = [];

        public void Report(SimProgress value)
        {
            lock (Reports) Reports.Add(value);
            onReport?.Invoke();
        }
    }
}
