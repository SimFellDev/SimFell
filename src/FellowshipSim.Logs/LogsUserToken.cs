namespace FellowshipSim.Logs;

public sealed record LogsUserToken(string AccessToken, string? RefreshToken, DateTime ExpiresUtc)
{
    public bool IsExpired => DateTime.UtcNow >= ExpiresUtc.AddMinutes(-1);
}
