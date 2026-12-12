using System.Text.Json;
using FellowshipSim.Core.Dungeons;
using FellowshipSim.Engine.Replay;
using FellowshipSim.Logs;

namespace FellowshipSim.UI.Services;

public sealed class DungeonImport(LogsSettingsStore settings)
{
    public async Task<ImportedDungeon> ReadAsync(string link, CancellationToken ct = default)
    {
        var parsed = ReportLink.Parse(link);
        var fightId = parsed.FightId ?? throw new ArgumentException("The link names no fight: open the fight on FellowshipLogs and copy its link.");
        var client = await settings.CreateClientAsync(ct) ?? throw new FellowshipLogsException("Sign in with FellowshipLogs first.");
        var fight = await client.GetDungeonFightAsync(parsed.ReportCode, fightId, ct);
        var current = fight[RawFightFile.ReportStartTime]?.GetValue<double?>() is not { } start
            || GamePatch.Current.Covers(DateTimeOffset.FromUnixTimeMilliseconds((long)start).UtcDateTime, fight[RawFightFile.LogVersion]?.GetValue<int?>());
        using var document = JsonSerializer.SerializeToDocument(fight);
        return new ImportedDungeon(DungeonReader.FromFight(document.RootElement), current);
    }
}
