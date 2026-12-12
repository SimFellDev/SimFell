namespace FellowshipSim.Core.Dungeons;

public sealed record PullJoin(string Pull, double? OffsetMs = null, double? OffsetPct = null, DeathCount? AfterDeaths = null,
    DeathCount? AfterDeathsTotal = null)
{
    public int Triggers => (OffsetMs != null ? 1 : 0) + (OffsetPct != null ? 1 : 0) + (AfterDeaths != null ? 1 : 0) + (AfterDeathsTotal != null ? 1 : 0);

    public string? Problem() => this switch
    {
        { Triggers: > 1 } => "pull_with has one trigger at most (offset_ms, offset_pct, after_deaths, after_deaths_total)",
        { OffsetMs: { } offset } when !(offset >= 0) => "offset_ms is 0 or more",
        { OffsetPct: { } pct } when !(pct > 0 && pct < Percentage.Whole) => "offset_pct is more than 0 and less than 100",
        { AfterDeaths: { } deaths } when deaths.Problem() is { } problem => $"after_deaths: {problem}",
        { AfterDeathsTotal: { } deaths } when deaths.Problem() is { } problem => $"after_deaths_total: {problem}",
        _ => null,
    };
}
