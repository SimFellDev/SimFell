using System.Runtime.InteropServices.JavaScript;
using System.Runtime.Versioning;
using System.Text.Json;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Import;
using FellowshipSim.Engine;
using FellowshipSim.Engine.Ranking;
using FellowshipSim.Engine.Replay;
using FellowshipSim.Logs;

namespace FellowshipSim.Web;

public static partial class SimWorker
{
    private static readonly Dictionary<int, SimChunks> Runs = new();

    [JSExport]
    public static void Start(int runId, string profileJson, string settingsJson) =>
        Runs[runId] = new SimChunks(Read<SimcProfile>(profileJson), Read<SimSettings>(settingsJson));

    [JSExport]
    public static string Chunk(int runId, int chunk) => JsonSerializer.Serialize(Runs[runId].Run(chunk), SimChunks.Json);

    [JSExport]
    public static void Finish(int runId) => Runs.Remove(runId);

    [JSExport]
    public static string Combine(string profileJson, string settingsJson, string[] chunksJson) =>
        JsonSerializer.Serialize(new SimChunks(Read<SimcProfile>(profileJson), Read<SimSettings>(settingsJson))
            .Combine(chunksJson.Select(Read<MonteCarloChunk>).ToList()), SimChunks.Json);

    private static readonly Dictionary<int, RankSims> Rankings = new();

    [JSExport]
    public static void StartRanking(int runId, string profileJson, string settingsJson, string optionsJson) =>
        Rankings[runId] = new RankSims(Read<SimcProfile>(profileJson), Read<SimSettings>(settingsJson), Read<RankOptions>(optionsJson));

    [JSExport]
    public static string RankBatch(int runId, string batchJson)
    {
        RankBatchReply reply;
        try
        {
            reply = new RankBatchReply(Rankings[runId].Run(Read<List<RankWork>>(batchJson)), null);
        }
        catch (SimEngineException exception)
        {
            reply = new RankBatchReply(null, exception.Message);
        }
        return JsonSerializer.Serialize(reply, SimChunks.Json);
    }

    [JSExport]
    public static void FinishRanking(int runId) => Rankings.Remove(runId);

    [JSExport]
    public static string EnumerateBag(string bagJson) => JsonSerializer.Serialize(new ScreenedBag(Read<BagRequest>(bagJson)).Enumeration(), SimChunks.Json);

    [JSExport]
    public static string SampleBag(string requestJson)
    {
        var request = Read<SampleRequest>(requestJson);
        return JsonSerializer.Serialize(new ScreenedBag(request.Bag).Sample(request.Count, request.MostOfACombination), SimChunks.Json);
    }

    [JSExport]
    public static string PickBag(string requestJson)
    {
        var request = Read<PickRequest>(requestJson);
        return JsonSerializer.Serialize(new ScreenedBag(request.Bag).Pick(request), SimChunks.Json);
    }

    private static RawFightHolder? HeldFight;

    [JSExport]
    public static void HoldFight(byte[] rawFight) => HeldFight = new RawFightHolder(rawFight);

    [JSExport]
    public static async Task<JSObject> Review(int playerId, int callId)
    {
        var fight = HeldFight ?? throw new InvalidOperationException("No fight is held for a review.");
        HeldFight = null;
        ReviewReply reply;
        try
        {
            var progress = new ProgressTo(callId);
            reply = new ReviewReply(await Task.Run(() => ReplayReview.Run(fight, playerId, progress: progress)), null);
        }
        catch (Exception exception) when (exception is NotSupportedException or ArgumentException)
        {
            reply = new ReviewReply(null, exception.Message);
        }
        return Bytes(reply.ToBytes());
    }

    [JSExport]
    public static async Task<string> ImportFight(int playerId, string profileJson, string settingsJson)
    {
        var fight = HeldFight ?? throw new InvalidOperationException("No fight is held for an import.");
        HeldFight = null;
        var profile = Read<SimcProfile>(profileJson);
        var settings = Read<SimSettings>(settingsJson);
        var imported = await Task.Run(() => FightImport.Run(fight.Take(), playerId, profile, settings));
        return JsonSerializer.Serialize(imported, SimChunks.Json);
    }

    [JSExport, SupportedOSPlatform("browser")]
    public static async Task<string> ImportPartyFight(string reportCode, int fightId, int playerId, string accessToken, string clientId,
        string clientSecret, string profileJson, string settingsJson, int callId)
    {
        using var http = new HttpClient();
        var client = accessToken.Length > 0 ? FellowshipLogsClient.ForUser(http, accessToken) : new FellowshipLogsClient(http, clientId, clientSecret);
        var progress = new ProgressTo(callId);
        ImportedProfile imported;
        try
        {
            progress.Report("Downloading the fight's party from FellowshipLogs");
            var download = new FightDownload();
            await client.DownloadFightAsync(reportCode, fightId, download, progress);
            var text = download.ToArray();
            await SavePartyFight(ReplayLibrary.PartyFightId(reportCode, fightId), text);
            var fight = new RawFightHolder(text);
            text = null;
            progress.Report("Reading the fight's dungeon, party and damage pattern");
            var profile = Read<SimcProfile>(profileJson);
            var settings = Read<SimSettings>(settingsJson);
            imported = await Task.Run(() => FightImport.Run(fight.Take(), playerId, profile, settings));
        }
        catch (Exception exception) when (exception is FellowshipLogsException or HttpRequestException)
        {
            imported = new ImportedProfile(null, exception.Message, null);
        }
        return JsonSerializer.Serialize(imported, SimChunks.Json);
    }

    [JSExport]
    public static async Task<JSObject> ReviewFight(string reportCode, int fightId, int playerId, string accessToken, string clientId,
        string clientSecret, int callId)
    {
        using var http = new HttpClient();
        var client = accessToken.Length > 0 ? FellowshipLogsClient.ForUser(http, accessToken) : new FellowshipLogsClient(http, clientId, clientSecret);
        return await ReviewFight(client, reportCode, fightId, playerId, new ProgressTo(callId));
    }

    internal static async Task<JSObject> ReviewFight(FellowshipLogsClient client, string reportCode, int fightId, int playerId,
        IProgress<string> progress)
    {
        ReviewReply reply;
        try
        {
            var fight = await Download(client, reportCode, fightId, playerId, progress);
            reply = new ReviewReply(await Task.Run(() => ReplayReview.Run(fight, playerId, progress: progress)), null);
        }
        catch (Exception exception) when (exception is FellowshipLogsException or HttpRequestException or NotSupportedException or ArgumentException)
        {
            reply = new ReviewReply(null, exception.Message);
        }
        return Bytes(reply.ToBytes());
    }

    private static async Task<RawFightHolder> Download(FellowshipLogsClient client, string reportCode, int fightId, int playerId,
        IProgress<string> progress)
    {
        progress.Report("Downloading the fight from FellowshipLogs");
        var download = new FightDownload();
        await client.DownloadFightAsync(reportCode, fightId, playerId, download, progress);
        var text = download.ToArray();
        await SaveFight(reportCode, fightId, playerId, text);
        return new RawFightHolder(text);
    }

    [JSExport]
    public static async Task<string> TraceFight(string profileJson, string settingsJson)
    {
        TraceReply reply;
        try
        {
            reply = new TraceReply(await new LocalSimEngine().TraceFightAsync(Read<SimcProfile>(profileJson), Read<SimSettings>(settingsJson)), null);
        }
        catch (SimEngineException exception)
        {
            reply = new TraceReply(null, exception.Message);
        }
        return JsonSerializer.Serialize(reply, SimChunks.Json);
    }

    [JSImport("saveFight", "simWorker")]
    private static partial Task SaveFight(string reportCode, int fightId, int playerId,
        [JSMarshalAs<JSType.MemoryView>] ArraySegment<byte> text);

    [JSImport("savePartyFight", "simWorker")]
    private static partial Task SavePartyFight(string fightKey, [JSMarshalAs<JSType.MemoryView>] ArraySegment<byte> text);

    [JSImport("bytes", "simWorker")]
    private static partial JSObject Bytes(byte[] bytes);

    [JSImport("progress", "simWorker")]
    private static partial void Progress(int callId, string text);

    private static T Read<T>(string json) => JsonSerializer.Deserialize<T>(json, SimChunks.Json)!;

    private sealed class ProgressTo(int callId) : IProgress<string>
    {
        public void Report(string value) => Progress(callId, value);
    }
}
