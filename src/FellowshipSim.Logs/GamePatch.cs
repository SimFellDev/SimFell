namespace FellowshipSim.Logs;

public sealed record GamePatch(string Name, DateOnly Released, int LogVersion)
{
    public static GamePatch Current { get; } = new("5.2.0", new DateOnly(2026, 12, 10), 10);

    public bool Covers(DateTime startUtc, int? logVersion) =>
        DateOnly.FromDateTime(startUtc) >= Released && (logVersion == null || logVersion >= LogVersion);
}
