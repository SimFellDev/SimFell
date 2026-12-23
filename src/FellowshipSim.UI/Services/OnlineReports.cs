using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace FellowshipSim.UI.Services;

public sealed class OnlineReports(OnlineReportsOptions options, LogsSignIn signIn, IHttpClientFactory httpClients)
{
    public const string HttpClientName = "online-reports";

    public const int MaxReportBytes = 4 * 1024 * 1024;

    private const string IdFormat = "N";

    private const string BearerScheme = "Bearer";

    private const string GzipMediaType = "application/gzip";

    private const int FirstRetrySeconds = 2;

    private const int LastRetrySeconds = 10;

    private static readonly JsonSerializerOptions EditJson = new(JsonSerializerOptions.Web) { DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull };

    private readonly ConcurrentDictionary<string, OnlineSaveState> _saves = new();

    private readonly ConcurrentDictionary<string, bool> _found = new();

    public IReadOnlyList<TimeSpan> RetryDelays { get; init; } = [TimeSpan.FromSeconds(FirstRetrySeconds), TimeSpan.FromSeconds(LastRetrySeconds)];

    public bool Enabled => options is { ApiAddress: not null, ReportsAddress: not null };

    public bool SavesSims => Enabled && signIn.SignedIn;

    public event Action<string>? Changed;

    public OnlineSaveState? SaveOf(string id) => _saves.TryGetValue(id, out var state) ? state : null;

    public async Task SaveAsync(SavedSim sim, CancellationToken ct = default)
    {
        Set(sim.Id, OnlineSaveState.Saving);
        try
        {
            var bytes = OnlineReportFile.Of(sim, options.EngineVersion).ToGzip();
            if (bytes.Length > MaxReportBytes) throw new OnlineReportException();
            await SendSaveAsync(sim.Id, bytes, ct);
            Set(sim.Id, OnlineSaveState.Saved);
        }
        catch (OnlineReportException)
        {
            Set(sim.Id, OnlineSaveState.Failed);
        }
    }

    public async Task<IReadOnlyList<OnlineReport>> ListAsync(CancellationToken ct = default)
    {
        using var response = await SendAsync(HttpMethod.Get, "me/reports", null, ct);
        try
        {
            return (await response.Content.ReadFromJsonAsync<OnlineReportList>(JsonSerializerOptions.Web, ct))?.Reports ?? [];
        }
        catch (JsonException)
        {
            throw new OnlineReportException();
        }
    }

    public async Task EditAsync(string id, OnlineReportEdit edit, CancellationToken ct = default)
    {
        using var response = await SendAsync(HttpMethod.Patch, PathOf(id), () => JsonContent.Create(edit, options: EditJson), ct);
    }

    public async Task DeleteAsync(string id, CancellationToken ct = default)
    {
        using var response = await SendAsync(HttpMethod.Delete, PathOf(id), null, ct);
        _saves.TryRemove(id, out _);
        _found.TryRemove(id, out _);
        Changed?.Invoke(id);
    }

    public async Task<SavedSim?> GetAsync(string id, CancellationToken ct = default)
    {
        if (!Enabled || !IsReportId(id)) return null;
        using var response = await ReadAsync(HttpMethod.Get, id, ct);
        if (IsMissing(response)) return null;
        if (!response.IsSuccessStatusCode) throw new OnlineReportException();
        _found[id] = true;
        return OnlineReportFile.Read(await response.Content.ReadAsStringAsync(ct)) ?? throw new OnlineReportException();
    }

    public async Task<bool?> HasAsync(string id, CancellationToken ct = default)
    {
        if (!Enabled || !IsReportId(id)) return false;
        if (_found.ContainsKey(id)) return true;
        try
        {
            using var response = await ReadAsync(HttpMethod.Head, id, ct);
            if (response.IsSuccessStatusCode) return _found[id] = true;
            return IsMissing(response) ? false : null;
        }
        catch (OnlineReportException)
        {
            return null;
        }
    }

    public static bool IsReportId(string id) => Guid.TryParseExact(id, IdFormat, out var parsed) && parsed.ToString(IdFormat) == id;

    private static string PathOf(string id) => $"reports/{Uri.EscapeDataString(id)}";

    private static bool IsMissing(HttpResponseMessage response) => response.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.NotFound;

    private void Set(string id, OnlineSaveState state)
    {
        _saves[id] = state;
        Changed?.Invoke(id);
    }

    private async Task SendSaveAsync(string id, byte[] bytes, CancellationToken ct)
    {
        for (var attempt = 0; ; attempt++)
        {
            try
            {
                using var response = await SendAsync(HttpMethod.Put, PathOf(id), () => GzipContent(bytes), ct);
                return;
            }
            catch (OnlineReportException exception) when (exception.CanRetry && attempt < RetryDelays.Count)
            {
                await Task.Delay(RetryDelays[attempt], ct);
            }
        }
    }

    private static ByteArrayContent GzipContent(byte[] bytes)
    {
        var content = new ByteArrayContent(bytes);
        content.Headers.ContentType = new MediaTypeHeaderValue(GzipMediaType);
        return content;
    }

    private async Task<HttpResponseMessage> ReadAsync(HttpMethod method, string id, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(method, $"{options.ReportsAddress!.TrimEnd('/')}/{id}.json");
        return await AnswerAsync(request, ct);
    }

    private async Task<HttpResponseMessage> SendAsync(HttpMethod method, string path, Func<HttpContent>? content, CancellationToken ct)
    {
        if (!Enabled) throw new OnlineReportException();
        var token = await TokenAsync(ct) ?? throw new OnlineReportException();
        using var request = new HttpRequestMessage(method, $"{options.ApiAddress!.TrimEnd('/')}/{path}") { Content = content?.Invoke() };
        request.Headers.Authorization = new AuthenticationHeaderValue(BearerScheme, token);
        var response = await AnswerAsync(request, ct);
        if (response.IsSuccessStatusCode) return response;
        using (response)
        {
            throw new OnlineReportException(response.StatusCode == HttpStatusCode.TooManyRequests || response.StatusCode >= HttpStatusCode.InternalServerError);
        }
    }

    private async Task<string?> TokenAsync(CancellationToken ct)
    {
        try
        {
            return await signIn.AccessTokenAsync(ct);
        }
        catch (HttpRequestException)
        {
            throw new OnlineReportException(canRetry: true);
        }
    }

    private async Task<HttpResponseMessage> AnswerAsync(HttpRequestMessage request, CancellationToken ct)
    {
        try
        {
            return await httpClients.CreateClient(HttpClientName).SendAsync(request, ct);
        }
        catch (Exception exception) when (exception is HttpRequestException || (exception is OperationCanceledException && !ct.IsCancellationRequested))
        {
            throw new OnlineReportException(canRetry: true);
        }
    }
}
