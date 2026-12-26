using System.Text.Json;
using FellowshipSim.Core.APL;
using FellowshipSim.Core.APL.Debugging;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Import;
using FellowshipSim.Engine;
using FellowshipSim.Engine.Ranking;
using FellowshipSim.Logs;

namespace FellowshipSim.Web;

public sealed class WorkerSimEngine(SimWorkerPool workers) : ISimEngine
{
    private readonly LocalSimEngine _local = new();

    public Task<IReadOnlyList<string>> GetHeroesAsync(CancellationToken ct = default) => _local.GetHeroesAsync(ct);

    public Task<AplVocabulary?> GetVocabularyAsync(string hero, CancellationToken ct = default) => _local.GetVocabularyAsync(hero, ct);

    public Task<AplExpressionCheck?> CheckExpressionAsync(string hero, string text, CancellationToken ct = default) =>
        _local.CheckExpressionAsync(hero, text, ct);

    public Task<AplExpressionCheck?> CheckActionListAsync(string hero, string text, CancellationToken ct = default) =>
        _local.CheckActionListAsync(hero, text, ct);

    public Task<AplDocumentActions> ParseActionListAsync(string text, CancellationToken ct = default) => _local.ParseActionListAsync(text, ct);

    public Task<AplDocumentText> WriteActionListAsync(IReadOnlyList<AplDocumentAction> actions, CancellationToken ct = default) =>
        _local.WriteActionListAsync(actions, ct);

    public async Task<ReviewArtifacts> ReviewAsync(Stream rawFight, int playerId, IProgress<string>? progress = null,
        CancellationToken ct = default)
    {
        var raw = new MemoryStream();
        await rawFight.CopyToAsync(raw, ct);
        var reply = ReviewReply.FromBytes(await workers.ReviewAsync(raw.ToArray(), playerId, progress));
        return reply.Review ?? throw new SimEngineException(reply.Error ?? "The replay gave no review.");
    }

    public async Task<ImportedProfile> ImportFightAsync(Stream wholeFight, int playerId, SimcProfile profile, SimSettings settings,
        CancellationToken ct = default)
    {
        var raw = new MemoryStream();
        await wholeFight.CopyToAsync(raw, ct);
        var json = await workers.ImportFightAsync(raw.ToArray(), playerId, JsonSerializer.Serialize(profile, SimChunks.Json),
            JsonSerializer.Serialize(settings, SimChunks.Json));
        return JsonSerializer.Deserialize<ImportedProfile>(json, SimChunks.Json)!;
    }

    public async Task<SimResult> SimulateAsync(SimcProfile profile, SimSettings settings, IProgress<SimProgress>? progress = null,
        CancellationToken ct = default)
    {
        SimChunks.NewSimulator(profile);
        settings = settings.Seeded();
        var chunks = new SimChunkProgress(settings);
        var json = await workers.SimulateAsync(JsonSerializer.Serialize(profile, SimChunks.Json),
            JsonSerializer.Serialize(settings, SimChunks.Json), chunks.ResultChunks, settings.DegreeOfParallelism,
            (chunk, fights) =>
            {
                var resultChunks = chunks.Add(chunk, fights);
                progress?.Report(chunks.Progress);
                return resultChunks;
            },
            ct);
        var result = JsonSerializer.Deserialize<SimResult>(json, SimChunks.Json)!;
        progress?.Report(SimChunks.Progress(settings, result.Iterations, settings.TargetError > 0 ? result.MarginPercent : null, done: true));
        return result;
    }

    public async Task<RankResult> RankAsync(RankRequest request, IProgress<RankProgress>? progress = null, CancellationToken ct = default)
    {
        request = request with { Settings = request.Settings.Seeded() };
        var run = new RankRun(request);
        SimChunks.CheckDungeon(request.Settings);
        SimChunks.NewSimulator(request.Base);
        await using (var ranking = await workers.StartRankingAsync(JsonSerializer.Serialize(request.Base, SimChunks.Json),
            JsonSerializer.Serialize(request.Settings, SimChunks.Json), JsonSerializer.Serialize(request.Options, SimChunks.Json),
            request.Settings.DegreeOfParallelism))
        {
            await run.RunStagesAsync(ranking.Workers, async (worker, batch, _) =>
            {
                var json = await ranking.RunAsync(worker, JsonSerializer.Serialize(batch, SimChunks.Json));
                var reply = JsonSerializer.Deserialize<RankBatchReply>(json, SimChunks.Json)!;
                return reply.Results ?? throw new SimEngineException(reply.Error ?? "The worker gave no fights.");
            }, progress, ct);
        }
        return await run.FinishAsync((profile, settings, fights) => SimulateAsync(profile, settings, fights, ct), progress);
    }

    public Task<BagEnumeration> EnumerateBagAsync(BagRequest bag, CancellationToken ct = default) =>
        BagAsync<BagRequest, BagEnumeration>(BagCall.EnumerateBag, bag, ct);

    public Task<IReadOnlyList<BagCandidate>> SampleBagAsync(SampleRequest request, CancellationToken ct = default) =>
        BagAsync<SampleRequest, IReadOnlyList<BagCandidate>>(BagCall.SampleBag, request, ct);

    public Task<ScreenPicks> PickBagAsync(PickRequest request, CancellationToken ct = default) =>
        BagAsync<PickRequest, ScreenPicks>(BagCall.PickBag, request, ct);

    private async Task<TReply> BagAsync<TRequest, TReply>(BagCall call, TRequest request, CancellationToken ct) =>
        JsonSerializer.Deserialize<TReply>(await workers.BagAsync(call, JsonSerializer.Serialize(request, SimChunks.Json), ct), SimChunks.Json)!;

    public async Task<AplFightTrace> TraceFightAsync(SimcProfile profile, SimSettings settings, CancellationToken ct = default)
    {
        SimChunks.CheckDungeon(settings);
        SimChunks.NewSimulator(profile);
        var json = await workers.TraceFightAsync(JsonSerializer.Serialize(profile, SimChunks.Json),
            JsonSerializer.Serialize(settings, SimChunks.Json));
        var reply = JsonSerializer.Deserialize<TraceReply>(json, SimChunks.Json)!;
        return reply.Trace ?? throw new SimEngineException(reply.Error ?? "The fight gave no trace.");
    }
}
