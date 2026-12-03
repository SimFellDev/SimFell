using FellowshipSim.Logs;
using Microsoft.Extensions.Configuration;

namespace FellowshipSim.UI.Services;

public sealed record LogsCredentials(string ClientId, string ClientSecret);

public sealed class LogsSettingsStore(IHttpClientFactory httpClients, IConfiguration configuration, LogsSignIn signIn)
{
    public const string ClientIdKey = "FELLOWSHIPLOGS_CLIENT_ID";
    public const string ClientSecretKey = "FELLOWSHIPLOGS_CLIENT_SECRET";

    public const string HttpClientName = "fellowshiplogs";

    public LogsCredentials? Credentials
    {
        get
        {
            string? id = configuration[ClientIdKey];
            string? secret = configuration[ClientSecretKey];
            return !string.IsNullOrWhiteSpace(id) && !string.IsNullOrWhiteSpace(secret) ? new LogsCredentials(id, secret) : null;
        }
    }

    public bool HasAccess => signIn.SignedIn || Credentials != null;

    public async Task<FellowshipLogsClient?> CreateClientAsync(CancellationToken ct = default) =>
        await signIn.AccessTokenAsync(ct) is { } token ? FellowshipLogsClient.ForUser(httpClients.CreateClient(HttpClientName), token)
        : Credentials is { } c ? Create(c) : null;

    public FellowshipLogsClient Create(LogsCredentials c) => new(httpClients.CreateClient(HttpClientName), c.ClientId, c.ClientSecret);
}
