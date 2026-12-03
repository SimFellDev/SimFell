namespace FellowshipSim.Logs;

public sealed record GamePatch(string Name, DateOnly Released, int LogVersion)
{
    public static GamePatch Current { get; } = new("0.5.1.0", new DateOnly(2026, 10, 29), 9);

    public bool Covers(DateTime startUtc, int? logVersion) =>
        DateOnly.FromDateTime(startUtc) >= Released && (logVersion == null || logVersion >= LogVersion);
}
