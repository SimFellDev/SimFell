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

    public const string NoAnswer = "The report service did not answer.";

    public const string TooLarge = "This sim is too large to save online. It is saved in this browser.";

    public const string SignInAgain = "Sign in with FellowshipLogs again to save sims online.";

    private const string IdFormat = "N";

    private const string BearerScheme = "Bearer";

    private const string GzipMediaType = "application/gzip";

    private const int FirstRetrySeconds = 2;

    private const int LastRetrySeconds = 10;

    private static readonly JsonSerializerOptions EditJson = new(JsonSerializerOptions.Web) { DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull };

    private readonly ConcurrentDictionary<string, OnlineSave> _saves = new();

    public IReadOnlyList<TimeSpan> RetryDelays { get; init; } = [TimeSpan.FromSeconds(FirstRetrySeconds), TimeSpan.FromSeconds(LastRetrySeconds)];

    public bool Enabled => options is { ApiAddress: not null, ReportsAddress: not null };

    public bool SavesSims => Enabled && signIn.SignedIn;

    public event Action<string>? Changed;

    public OnlineSave? SaveOf(string id) => _saves.GetValueOrDefault(id);

    public async Task SaveAsync(SavedSim sim, CancellationToken ct = default)
    {
        Set(sim.Id, new OnlineSave(OnlineSaveState.Saving));
        try
        {
            var bytes = OnlineReportFile.Of(sim, options.EngineVersion).ToGzip();
            if (bytes.Length > MaxReportBytes) throw new OnlineReportException(TooLarge);
            await SendSaveAsync(sim.Id, bytes, ct);
            Set(sim.Id, new OnlineSave(OnlineSaveState.Saved));
        }
        catch (OnlineReportException exception)
        {
            Set(sim.Id, new OnlineSave(OnlineSaveState.Failed, exception.Message));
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
            throw new OnlineReportException(NoAnswer);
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
        Changed?.Invoke(id);
    }

    public async Task<SavedSim?> GetAsync(string id, CancellationToken ct = default)
    {
        if (!Enabled || !IsReportId(id)) return null;
        using var response = await ReadAsync(HttpMethod.Get, id, ct);
        if (IsMissing(response)) return null;
        if (!response.IsSuccessStatusCode) throw new OnlineReportException(NoAnswer);
        return OnlineReportFile.Read(await response.Content.ReadAsStringAsync(ct))
            ?? throw new OnlineReportException("This version of SimFell cannot read the report. Reload the page for the newest version.");
    }

    public async Task<bool?> HasAsync(string id, CancellationToken ct = default)
    {
        if (!Enabled || !IsReportId(id)) return false;
        try
        {
            using var response = await ReadAsync(HttpMethod.Head, id, ct);
            if (response.IsSuccessStatusCode) return true;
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

    private void Set(string id, OnlineSave save)
    {
        _saves[id] = save;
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
        if (!Enabled) throw new OnlineReportException("This app saves no sims online.");
        var token = await TokenAsync(ct) ?? throw new OnlineReportException(SignInAgain);
        using var request = new HttpRequestMessage(method, $"{options.ApiAddress!.TrimEnd('/')}/{path}") { Content = content?.Invoke() };
        request.Headers.Authorization = new AuthenticationHeaderValue(BearerScheme, token);
        var response = await AnswerAsync(request, ct);
        if (response.IsSuccessStatusCode) return response;
        using (response)
        {
            if (response.StatusCode == HttpStatusCode.Unauthorized) throw new OnlineReportException(SignInAgain);
            var canRetry = response.StatusCode == HttpStatusCode.TooManyRequests || response.StatusCode >= HttpStatusCode.InternalServerError;
            throw new OnlineReportException(await ProblemOf(response, ct), canRetry);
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
            throw new OnlineReportException(NoAnswer, canRetry: true);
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
            throw new OnlineReportException(NoAnswer, canRetry: true);
        }
    }

    private static async Task<string> ProblemOf(HttpResponseMessage response, CancellationToken ct)
    {
        try
        {
            return (await response.Content.ReadFromJsonAsync<OnlineReportError>(JsonSerializerOptions.Web, ct))?.Error ?? NoAnswer;
        }
        catch (JsonException)
        {
            return NoAnswer;
        }
    }
}
