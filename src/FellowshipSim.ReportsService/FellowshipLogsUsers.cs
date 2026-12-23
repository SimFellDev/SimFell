using System.Buffers.Text;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace FellowshipSim.ReportsService;

public sealed class FellowshipLogsUsers(HttpClient http, Uri userApi, string clientId)
{
    private const string BearerScheme = "Bearer";

    private const string AudienceClaim = "aud";

    private const string CurrentUserQuery = "{ userData { currentUser { id } } }";

    private const char TokenSeparator = '.';

    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);

    public async Task<long> UserOfAsync(string? authorization)
    {
        if (TokenOf(authorization) is not { } token || !IsForClient(token)) throw SignInAgain();
        using var response = await SendAsync(token);
        if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden) throw SignInAgain();
        if (!response.IsSuccessStatusCode) throw NoAnswer();
        return await ReadUserAsync(response) is { } id and > 0 ? id : throw SignInAgain();
    }

    private static string? TokenOf(string? authorization) =>
        AuthenticationHeaderValue.TryParse(authorization, out var header) && header.Scheme.Equals(BearerScheme, StringComparison.OrdinalIgnoreCase)
        && header.Parameter is { Length: > 0 } token && !token.Any(char.IsWhiteSpace) ? token : null;

    private bool IsForClient(string token)
    {
        try
        {
            if (token.Split(TokenSeparator) is not [_, var claims, ..]) return false;
            using var json = JsonDocument.Parse(Base64Url.DecodeFromChars(claims));
            if (json.RootElement.ValueKind != JsonValueKind.Object || !json.RootElement.TryGetProperty(AudienceClaim, out var audience)) return false;
            return audience.ValueKind == JsonValueKind.Array ? audience.EnumerateArray().Any(IsClient) : IsClient(audience);
        }
        catch (Exception exception) when (exception is FormatException or JsonException)
        {
            return false;
        }
    }

    private bool IsClient(JsonElement audience) => audience.ValueKind == JsonValueKind.String && audience.ValueEquals(clientId);

    private async Task<HttpResponseMessage> SendAsync(string token)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, userApi) { Content = JsonContent.Create(new UserQuery(CurrentUserQuery), ServiceJson.Default.UserQuery) };
        request.Headers.Authorization = new AuthenticationHeaderValue(BearerScheme, token);
        using var timeout = new CancellationTokenSource(Timeout);
        try
        {
            return await http.SendAsync(request, timeout.Token);
        }
        catch (Exception exception) when (exception is HttpRequestException or OperationCanceledException)
        {
            throw NoAnswer();
        }
    }

    private static async Task<long?> ReadUserAsync(HttpResponseMessage response)
    {
        try
        {
            return (await response.Content.ReadFromJsonAsync(ServiceJson.Default.Answer))?.Data?.UserData?.CurrentUser?.Id;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static RequestException SignInAgain() => new(HttpStatusCode.Unauthorized, "Sign in to FellowshipLogs again.");

    private static RequestException NoAnswer() => new(HttpStatusCode.ServiceUnavailable, "FellowshipLogs did not answer. Try again.");

    public sealed record UserQuery(string Query);

    public sealed record Answer(AnswerData? Data);

    public sealed record AnswerData(UserData? UserData);

    public sealed record UserData(User? CurrentUser);

    public sealed record User(long Id);
}
