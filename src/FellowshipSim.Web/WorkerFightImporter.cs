using System.Text.Json;
using FellowshipSim.Core.Import;
using FellowshipSim.Engine;
using FellowshipSim.Logs;
using FellowshipSim.UI.Services;

namespace FellowshipSim.Web;

public sealed class WorkerFightImporter(SimWorkerPool workers, LogsSettingsStore settings, LogsSignIn signIn) : IFightImporter
{
    public async Task<ImportedProfile> ImportAsync(string reportCode, int fightId, int playerId, SimcProfile profile, SimSettings fightSettings,
        IProgress<string>? progress = null, CancellationToken ct = default)
    {
        string? token = await signIn.AccessTokenAsync(ct);
        var credentials = token == null ? settings.Credentials : null;
        if (token == null && credentials == null) throw new FellowshipLogsException("Sign in with FellowshipLogs to download fights.");
        string json = await workers.ImportPartyFightAsync(reportCode, fightId, playerId, token, credentials,
            JsonSerializer.Serialize(profile, SimChunks.Json), JsonSerializer.Serialize(fightSettings, SimChunks.Json), progress);
        return JsonSerializer.Deserialize<ImportedProfile>(json, SimChunks.Json)!;
    }
}
