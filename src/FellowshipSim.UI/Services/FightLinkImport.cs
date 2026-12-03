using FellowshipSim.Core.Import;
using FellowshipSim.Engine;
using FellowshipSim.Logs;

namespace FellowshipSim.UI.Services;

public sealed class FightLinkImport(IFightImporter importer)
{
    public Task<ImportedProfile> ImportAsync(string link, SimcProfile profile, SimSettings settings, IProgress<string>? progress = null,
        CancellationToken ct = default)
    {
        var parsed = ReportLink.Parse(link);
        int fightId = parsed.FightId ?? throw new ArgumentException("The link names no fight: open the fight on FellowshipLogs and copy its link.");
        int playerId = parsed.PlayerId ?? throw new ArgumentException("The link names no player: open the player in the fight on FellowshipLogs and copy its link.");
        return importer.ImportAsync(parsed.ReportCode, fightId, playerId, profile, settings, progress, ct);
    }
}
