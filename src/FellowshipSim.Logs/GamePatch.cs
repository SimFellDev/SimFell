namespace FellowshipSim.Logs;

/// <summary>
/// A game patch: its name, the day it went live, and the combat-log format version (FellowshipLogs' report
/// <c>logVersion</c>) its logs have. The report's <c>gameVersion</c> is 1 for every patch, so it tells patches apart by
/// neither.
/// </summary>
public sealed record GamePatch(string Name, DateOnly Released, int LogVersion)
{
    /// <summary>
    /// The patch the engine models: 0.5.1.0, the live version on Steam. Its Steam news post is of 2026-10-28 20:37 UTC,
    /// and it was live by 2026-10-29 09:14 UTC. Its logs have format version 9, the same as 0.5.0.0's (reports of
    /// 2026-10-28, 10-29, 10-31 and 11-02), so the release day alone tells the two patches apart.
    /// </summary>
    public static GamePatch Current { get; } = new("0.5.1.0", new DateOnly(2026, 10, 29), 9);

    /// <summary>
    /// True when a log that started at <paramref name="startUtc"/> is from this patch or later: started on or after the
    /// day it went live, with its log format or a later one (<paramref name="logVersion"/> null when unknown).
    /// </summary>
    public bool Covers(DateTime startUtc, int? logVersion) =>
        DateOnly.FromDateTime(startUtc) >= Released && (logVersion == null || logVersion >= LogVersion);
}
