using FellowshipSim.Logs;

namespace FellowshipSim.UI.Services;

public interface ISignInLauncher
{
    Task<LogsUserToken?> SignInAsync(HttpClient http, string returnTo, CancellationToken ct);

    Task<PendingSignIn?> TakePendingAsync();
}

public sealed record PendingSignIn(string Verifier, string State, string Redirect, string ReturnTo);
