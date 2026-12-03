using FellowshipSim.Engine;
using FellowshipSim.Engine.Jobs;
using FellowshipSim.Logs;
using FellowshipSim.UI.Services;

namespace FellowshipSim.Web;

public sealed class WorkerFightReviewer(SimWorkerPool workers, LogsSettingsStore settings, LogsSignIn signIn) : IFightReviewer
{
    public async Task<ReviewArtifacts> ReviewAsync(string reportCode, int fightId, int playerId, SimJobContext context)
    {
        string? token = await signIn.AccessTokenAsync(context.CancellationToken);
        var credentials = token == null ? settings.Credentials : null;
        if (token == null && credentials == null) throw new FellowshipLogsException("Sign in with FellowshipLogs to download fights.");
        var reply = ReviewReply.FromBytes(await workers.ReviewFightAsync(reportCode, fightId, playerId, token, credentials, context));
        return reply.Review ?? throw new SimEngineException(reply.Error ?? "The replay gave no review.");
    }
}
