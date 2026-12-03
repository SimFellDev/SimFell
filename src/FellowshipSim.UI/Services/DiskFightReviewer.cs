using FellowshipSim.Engine;
using FellowshipSim.Engine.Jobs;
using FellowshipSim.Logs;

namespace FellowshipSim.UI.Services;

public sealed class DiskFightReviewer(ReplayLibrary library, LogsSettingsStore settings, ISimEngine engine) : IFightReviewer
{
    public async Task<ReviewArtifacts> ReviewAsync(string reportCode, int fightId, int playerId, SimJobContext context)
    {
        var ct = context.CancellationToken;
        string rawFight = await library.GetRawFightFileAsync(await settings.CreateClientAsync(ct), reportCode, fightId, playerId, context, ct);
        context.Report("Replaying the fight");
        await using var fight = File.OpenRead(rawFight);
        return await engine.ReviewAsync(fight, playerId, context, ct);
    }
}
