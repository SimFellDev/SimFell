using System.Text.Json;
using FellowshipSim.Logs;
using Microsoft.Extensions.DependencyInjection;

namespace FellowshipSim.UI.Services;

public sealed class LogsSignIn(ReplayLibrary library, IHttpClientFactory httpClients, IServiceProvider services)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerOptions.Web) { WriteIndented = true };

    private ISignInLauncher? Launcher => services.GetService<ISignInLauncher>();

    private HttpClient Http => httpClients.CreateClient(LogsSettingsStore.HttpClientName);

    private string TokenPath => Path.Combine(library.DataDirectory, "signin.json");

    public bool CanSignIn => Launcher != null;

    public bool SignedIn => Load() != null;

    public event Action? Changed;

    public async Task SignInAsync(string returnTo, CancellationToken ct = default)
    {
        var launcher = Launcher ?? throw new InvalidOperationException("This app has no FellowshipLogs sign-in.");
        if (await launcher.SignInAsync(Http, returnTo, ct) is { } token) Save(token);
    }

    public async Task<string> CompleteAsync(Uri uri, CancellationToken ct = default)
    {
        var query = Query(uri.Query);
        var pending = Launcher is { } launcher ? await launcher.TakePendingAsync() : null;
        if (query.TryGetValue("error", out var error)) throw new FellowshipLogsException(error == "access_denied" ? "Signing in was cancelled." : $"FellowshipLogs did not sign you in ({error}).");
        if (pending == null || !query.TryGetValue("state", out var state) || state != pending.State || !query.TryGetValue("code", out var code))
        {
            throw new FellowshipLogsException("This sign-in did not start here. Sign in again.");
        }
        Save(await FellowshipLogsSignIn.ExchangeAsync(Http, code, pending.Verifier, pending.Redirect, ct));
        return pending.ReturnTo;
    }

    public async Task<string?> AccessTokenAsync(CancellationToken ct = default)
    {
        if (Load() is not { } token) return null;
        if (!token.IsExpired) return token.AccessToken;
        if (token.RefreshToken is { } refresh)
        {
            try
            {
                var renewed = await FellowshipLogsSignIn.RefreshAsync(Http, refresh, ct);
                Save(renewed);
                return renewed.AccessToken;
            }
            catch (FellowshipLogsException)
            {
            }
        }
        SignOut();
        return null;
    }

    public void SignOut()
    {
        if (File.Exists(TokenPath)) File.Delete(TokenPath);
        Changed?.Invoke();
    }

    private LogsUserToken? Load()
    {
        try
        {
            return File.Exists(TokenPath) ? JsonSerializer.Deserialize<LogsUserToken>(File.ReadAllText(TokenPath), Json) : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private void Save(LogsUserToken token)
    {
        File.WriteAllText(TokenPath, JsonSerializer.Serialize(token, Json));
        Changed?.Invoke();
    }

    internal static Dictionary<string, string> Query(string query) =>
        query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries)
            .Select(pair => pair.Split('=', 2))
            .GroupBy(p => Uri.UnescapeDataString(p[0]))
            .ToDictionary(g => g.Key, g => g.First().Length > 1 ? Uri.UnescapeDataString(g.First()[1].Replace('+', ' ')) : "");
}
