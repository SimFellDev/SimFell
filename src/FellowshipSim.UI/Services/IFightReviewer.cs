using FellowshipSim.Engine.Jobs;
using FellowshipSim.Logs;

namespace FellowshipSim.UI.Services;

public interface IFightReviewer
{
    Task<ReviewArtifacts> ReviewAsync(string reportCode, int fightId, int playerId, SimJobContext context);
}
