using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using FellowshipSim.Core.APL;
using FellowshipSim.Core.APL.Debugging;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Import;
using FellowshipSim.Engine;
using FellowshipSim.Engine.Ranking;
using FellowshipSim.Logs;

namespace FellowshipSim.Service.Services;

public sealed class RemoteSimEngine : ISimEngine
{
    public static readonly TimeSpan RequestTimeout = TimeSpan.FromMinutes(10);

    private const string EngineKeySetting = "EngineKey";
    private const string ErrorProperty = "error";

    private static readonly JsonSerializerOptions Json = JsonSerializerOptions.Web;
    private readonly HttpClient _http;

    public RemoteSimEngine(HttpClient http, IConfiguration configuration)
    {
        _http = http;
        _http.BaseAddress ??= new Uri("http://engine");
        _http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer",
            configuration[EngineKeySetting] ?? throw new InvalidOperationException("Set EngineKey: the key the engine expects with each request."));
    }

    public async Task<IReadOnlyList<string>> GetHeroesAsync(CancellationToken ct = default) =>
        (await SendAsync<List<string>>(HttpMethod.Get, "heroes", null, ct))!;

    public Task<AplVocabulary?> GetVocabularyAsync(string hero, CancellationToken ct = default) =>
        SendAsync<AplVocabulary>(HttpMethod.Get, $"apl/heroes/{Uri.EscapeDataString(hero)}/vocabulary", null, ct, notFoundIsNull: true);

    public Task<AplExpressionCheck?> CheckExpressionAsync(string hero, string text, CancellationToken ct = default) =>
        SendAsync<AplExpressionCheck>(HttpMethod.Post, $"apl/heroes/{Uri.EscapeDataString(hero)}/check",
            JsonContent.Create(new AplText(text), options: Json), ct, notFoundIsNull: true);

    public Task<AplExpressionCheck?> CheckActionListAsync(string hero, string text, CancellationToken ct = default) =>
        SendAsync<AplExpressionCheck>(HttpMethod.Post, $"apl/heroes/{Uri.EscapeDataString(hero)}/check-list",
            JsonContent.Create(new AplText(text), options: Json), ct, notFoundIsNull: true);

    public async Task<AplDocumentActions> ParseActionListAsync(string text, CancellationToken ct = default) =>
        (await SendAsync<AplDocumentActions>(HttpMethod.Post, "apl/parse", JsonContent.Create(new AplText(text), options: Json), ct))!;

    public async Task<AplDocumentText> WriteActionListAsync(IReadOnlyList<AplDocumentAction> actions, CancellationToken ct = default) =>
        (await SendAsync<AplDocumentText>(HttpMethod.Post, "apl/write",
            JsonContent.Create(new AplDocumentActions(actions), options: Json), ct))!;

    public async Task<ReviewArtifacts> ReviewAsync(Stream rawFight, int playerId, IProgress<string>? progress = null,
        CancellationToken ct = default)
    {
        var content = new StreamContent(rawFight);
        content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
        return (await SendAsync<ReviewArtifacts>(HttpMethod.Post, $"reviews?playerId={playerId}", content, ct))!;
    }

    public async Task<ImportedProfile> ImportFightAsync(Stream wholeFight, int playerId, SimcProfile profile, SimSettings settings,
        CancellationToken ct = default)
    {
        var fight = new StreamContent(wholeFight);
        fight.Headers.ContentType = new MediaTypeHeaderValue("application/json");
        var content = new MultipartFormDataContent
        {
            { new StringContent(JsonSerializer.Serialize(new SimRequest(profile, settings), Json)), "request" },
            { fight, "fight", "fight.raw.json" },
        };
        return (await SendAsync<ImportedProfile>(HttpMethod.Post, $"imports?playerId={playerId}", content, ct))!;
    }

    public Task<SimResult> SimulateAsync(SimcProfile profile, SimSettings settings, IProgress<SimProgress>? progress = null,
        CancellationToken ct = default) =>
        StreamAsync<SimProgress, SimResult, SimStreamLine>("sims", JsonContent.Create(new SimRequest(profile, settings), options: Json), progress, ct);

    public Task<RankResult> RankAsync(RankRequest request, IProgress<RankProgress>? progress = null, CancellationToken ct = default) =>
        StreamAsync<RankProgress, RankResult, RankStreamLine>("rankings", JsonContent.Create(request, options: Json), progress, ct);

    private async Task<TResult> StreamAsync<TProgress, TResult, TLine>(string path, HttpContent content, IProgress<TProgress>? progress,
        CancellationToken ct) where TProgress : class where TResult : class where TLine : StreamLine<TProgress, TResult>
    {
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, path) { Content = content };
            using var response = await _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
            await EnsureAcceptedAsync(response, ct);
            await using var body = await response.Content.ReadAsStreamAsync(ct);
            using var reader = new StreamReader(body);
            while (await reader.ReadLineAsync(ct) is { } text)
            {
                if (text.Length == 0) continue;
                var line = JsonSerializer.Deserialize<TLine>(text, SimStreamLine.Json);
                if (line?.Error is { } error) throw new SimEngineException(error);
                if (line?.Result is { } result) return result;
                if (line?.Progress is { } report) progress?.Report(report);
            }
            throw new HttpRequestException($"The engine server ended the stream of {path} with no result.");
        }
        catch (Exception exception) when (ct.IsCancellationRequested && exception is not OperationCanceledException)
        {
            throw new OperationCanceledException(null, exception, ct);
        }
    }

    public async Task<AplFightTrace> TraceFightAsync(SimcProfile profile, SimSettings settings, CancellationToken ct = default) =>
        (await SendAsync<AplFightTrace>(HttpMethod.Post, "sims/trace",
            JsonContent.Create(new SimRequest(profile, settings), options: Json), ct, replyJson: SimChunks.Json))!;

    private async Task<T?> SendAsync<T>(HttpMethod method, string path, HttpContent? content, CancellationToken ct,
        bool notFoundIsNull = false, JsonSerializerOptions? replyJson = null) where T : class
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(RequestTimeout);
        var request = new HttpRequestMessage(method, path) { Content = content };
        try
        {
            using var response = await _http.SendAsync(request, timeout.Token);
            if (notFoundIsNull && response.StatusCode == HttpStatusCode.NotFound) return null;
            await EnsureAcceptedAsync(response, timeout.Token);
            return await response.Content.ReadFromJsonAsync<T>(replyJson ?? Json, timeout.Token)
                ?? throw new HttpRequestException($"The engine server sent an empty reply to {path}.");
        }
        catch (OperationCanceledException exception) when (!ct.IsCancellationRequested)
        {
            throw new TimeoutException($"The engine server sent no reply to {path} in {RequestTimeout.TotalMinutes} minutes.", exception);
        }
    }

    private static async Task EnsureAcceptedAsync(HttpResponseMessage response, CancellationToken ct)
    {
        if (response.IsSuccessStatusCode) return;
        var error = await ErrorOfAsync(response, ct);
        if (response.StatusCode == HttpStatusCode.BadRequest && error != null) throw new SimEngineException(error);
        throw new HttpRequestException($"The engine server refused the request ({(int)response.StatusCode}){(error == null ? "." : $": {error}")}",
            null, response.StatusCode);
    }

    private static async Task<string?> ErrorOfAsync(HttpResponseMessage response, CancellationToken ct)
    {
        var text = await response.Content.ReadAsStringAsync(ct);
        try
        {
            return JsonNode.Parse(text)?[ErrorProperty]?.GetValue<string>();
        }
        catch (Exception exception) when (exception is JsonException or InvalidOperationException)
        {
            return null;
        }
    }
}
