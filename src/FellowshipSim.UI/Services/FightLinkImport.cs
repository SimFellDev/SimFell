using FellowshipSim.Core.Import;
using FellowshipSim.Engine;
using FellowshipSim.Logs;

namespace FellowshipSim.UI.Services;

/// <summary>
/// The profile of a player's logged fight from its FellowshipLogs link (<c>?fight=N&amp;source=P</c>): the fight's dungeon,
/// party and damage pattern with a character and settings (<see cref="IFightImporter"/>).
/// </summary>
public sealed class FightLinkImport(IFightImporter importer)
{
    /// <summary>
    /// The imported profile of the player and fight <paramref name="link"/> names, with <paramref name="profile"/>'s character
    /// and <paramref name="settings"/>. Throws <see cref="ArgumentException"/> for a link with no fight or no player, and
    /// <see cref="FellowshipLogsException"/> when FellowshipLogs cannot be asked.
    /// </summary>
    public Task<ImportedProfile> ImportAsync(string link, SimcProfile profile, SimSettings settings, IProgress<string>? progress = null,
        CancellationToken ct = default)
    {
        var parsed = ReportLink.Parse(link);
        int fightId = parsed.FightId ?? throw new ArgumentException("The link names no fight: open the fight on FellowshipLogs and copy its link.");
        int playerId = parsed.PlayerId ?? throw new ArgumentException("The link names no player: open the player in the fight on FellowshipLogs and copy its link.");
        return importer.ImportAsync(parsed.ReportCode, fightId, playerId, profile, settings, progress, ct);
    }
}
