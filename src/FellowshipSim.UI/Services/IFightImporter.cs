using FellowshipSim.Core.Import;
using FellowshipSim.Engine;

namespace FellowshipSim.UI.Services;

public interface IFightImporter
{
    Task<ImportedProfile> ImportAsync(string reportCode, int fightId, int playerId, SimcProfile profile, SimSettings settings,
        IProgress<string>? progress = null, CancellationToken ct = default);
}
