using FellowshipSim.Engine;
using FellowshipSim.Logs;
using FellowshipSim.UI.Replay;

namespace FellowshipSim.UI.Services;

public sealed class ReportLookup(ReplayLibrary library, LogsSettingsStore settings, ISimEngine engine)
{
    public async Task<Report> FindAsync(string link, CancellationToken ct = default)
    {
        var parsed = ReportLink.Parse(link);
        var client = await settings.CreateClientAsync(ct)
                     ?? throw new FellowshipLogsException("Sign in with FellowshipLogs first.");
        var summary = await client.GetSummaryAsync(parsed.ReportCode, ct);
        var heroes = (await engine.GetHeroesAsync(ct)).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var downloaded = library.ListDownloadedFights().Where(f => f.ReportCode == parsed.ReportCode).Select(f => new PickedIds(f.FightId, f.PlayerId)).ToHashSet();
        return new Report(
            summary.Code,
            summary.Title,
            DateTimeOffset.FromUnixTimeMilliseconds(summary.StartTime).UtcDateTime,
            parsed.FightId,
            parsed.PlayerId,
            summary.Fights.Select(f => new ReportFight(
                f.Id, f.Name, f.Kill, f.DurationSeconds,
                f.Players.Select(p => new FightPlayer(p.Id, p.Name, p.Hero, heroes.Contains(p.Hero), downloaded.Contains(new PickedIds(f.Id, p.Id)))).ToList())).ToList(),
            summary.LogVersion);
    }
}
