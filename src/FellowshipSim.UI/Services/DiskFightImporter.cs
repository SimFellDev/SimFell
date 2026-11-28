using FellowshipSim.Core.Import;
using FellowshipSim.Engine;
using FellowshipSim.Logs;

namespace FellowshipSim.UI.Services;

/// <summary>
/// The fight's party file downloaded to the data folder (<see cref="ReplayLibrary.GetPartyFightFileAsync"/>, kept for the
/// next import), then imported by the engine.
/// </summary>
public sealed class DiskFightImporter(ReplayLibrary library, LogsSettingsStore settings, ISimEngine engine) : IFightImporter
{
    public async Task<ImportedProfile> ImportAsync(string reportCode, int fightId, int playerId, SimcProfile profile, SimSettings fightSettings,
        IProgress<string>? progress = null, CancellationToken ct = default)
    {
        string path = await library.GetPartyFightFileAsync(await settings.CreateClientAsync(ct), reportCode, fightId, progress, ct);
        progress?.Report("Reading the fight's dungeon, party and damage pattern");
        await using var fight = File.OpenRead(path);
        return await engine.ImportFightAsync(fight, playerId, profile, fightSettings, ct);
    }
}
