using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;

namespace FellowshipSim.Logs;

public static class FellowshipLogsSignIn
{
    public const string ClientId = "01a184e8-f34e-721e-9067-1fe8884bc1ca";

    public const string AuthorizeUrl = "https://www.fellowshiplogs.com/oauth/authorize";

    public const string SiteRedirect = "https://simfelldev.github.io/signin";

    public const string LoopbackRedirect = "http://127.0.0.1:47213/signin";

    public const int LoopbackPort = 47213;

    public const string LocalSiteRedirect = "http://127.0.0.1:5000/signin";

    public const string RefreshTokenField = "refresh_token";

    private const int VerifierByteCount = 32;

    private const int StateByteCount = 16;

    public static string NewVerifier() => Base64Url(RandomNumberGenerator.GetBytes(VerifierByteCount));

    public static string NewState() => Base64Url(RandomNumberGenerator.GetBytes(StateByteCount));

    public static string Challenge(string verifier) => Base64Url(SHA256.HashData(Encoding.ASCII.GetBytes(verifier)));

    public static string AuthorizeUri(string redirect, string verifier, string state) =>
        $"{AuthorizeUrl}?response_type=code&client_id={ClientId}&redirect_uri={Uri.EscapeDataString(redirect)}" +
        $"&code_challenge={Challenge(verifier)}&code_challenge_method=S256&state={Uri.EscapeDataString(state)}";

    public static Task<LogsUserToken> ExchangeAsync(HttpClient http, string code, string verifier, string redirect, CancellationToken ct = default) =>
        TokenAsync(http, [
            new("grant_type", "authorization_code"), new("client_id", ClientId), new("code", code),
            new("code_verifier", verifier), new("redirect_uri", redirect),
        ], ct);

    public static Task<LogsUserToken> RefreshAsync(HttpClient http, string refreshToken, CancellationToken ct = default) =>
        TokenAsync(http, [new("grant_type", "refresh_token"), new("client_id", ClientId), new("refresh_token", refreshToken)], ct);

    private static async Task<LogsUserToken> TokenAsync(HttpClient http, KeyValuePair<string, string>[] form, CancellationToken ct)
    {
        using var response = await http.PostAsync(FellowshipLogsClient.TokenUrl, new FormUrlEncodedContent(form), ct);
        var body = await response.Content.ReadAsStringAsync(ct);
        if (!response.IsSuccessStatusCode)
        {
            throw new FellowshipLogsException($"FellowshipLogs did not sign you in ({(int)response.StatusCode}). Try signing in again.");
        }
        var json = JsonNode.Parse(body);
        var token = json?[FellowshipLogsClient.AccessTokenField]?.GetValue<string>() ?? throw new FellowshipLogsException("FellowshipLogs returned no access token.");
        var lifetime = json[FellowshipLogsClient.ExpiresInField]?.GetValue<double>() ?? FellowshipLogsClient.DefaultTokenLifetimeSeconds;
        return new LogsUserToken(token, json[RefreshTokenField]?.GetValue<string>(), DateTime.UtcNow.AddSeconds(lifetime));
    }

    private static string Base64Url(byte[] bytes) => Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}
