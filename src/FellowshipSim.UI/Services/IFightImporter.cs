using FellowshipSim.Core.Import;
using FellowshipSim.Engine;

namespace FellowshipSim.UI.Services;

/// <summary>
/// Gets a logged fight's party file and imports one of its players into a profile (<see cref="ISimEngine.ImportFightAsync"/>)
/// for <see cref="FightLinkImport"/>. <see cref="DiskFightImporter"/> downloads the party file to the data folder and imports
/// it with the engine; the browser app downloads and imports it on a sim worker, so the fight never sits in the page's memory.
/// </summary>
public interface IFightImporter
{
    Task<ImportedProfile> ImportAsync(string reportCode, int fightId, int playerId, SimcProfile profile, SimSettings settings,
        IProgress<string>? progress = null, CancellationToken ct = default);
}
