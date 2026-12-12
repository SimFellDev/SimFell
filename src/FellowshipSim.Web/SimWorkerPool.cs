using System.Reflection;
using FellowshipSim.Core.Engine;
using FellowshipSim.Engine;
using FellowshipSim.UI.Services;
using Microsoft.JSInterop;

namespace FellowshipSim.Web;

public sealed class SimWorkerPool(IJSRuntime jsRuntime)
{
    private const string BuildStampKey = "BuildStamp";
    private const string ErrorPrefix = "Error: ";

    private IJSObjectReference? _pool;
    private int _nextRun;

    private static readonly string BuildStamp = typeof(SimWorkerPool).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
        .FirstOrDefault(a => a.Key == BuildStampKey)?.Value ?? "0";

    private async Task<IJSObjectReference> PoolAsync() =>
        _pool ??= await jsRuntime.InvokeAsync<IJSObjectReference>("import", $"./sim/simPool.jsRuntime?v={BuildStamp}");

    public async Task<int> SizeAsync() => await (await PoolAsync()).InvokeAsync<int>("size");

    public async Task<int> CoresAsync() => await (await PoolAsync()).InvokeAsync<int>("cores");

    public async Task<string> SimulateAsync(string profileJson, string settingsJson, int chunkCount, int? workers,
        Func<int, TargetErrorMoments, int> chunkDone, CancellationToken ct)
    {
        var pool = await PoolAsync();
        var run = Interlocked.Increment(ref _nextRun);
        using var sink = DotNetObjectReference.Create(new Sink(chunkDone, null));
        await using var stop = ct.Register(() => _ = pool.InvokeVoidAsync("cancel", run).AsTask());
        try
        {
            return await pool.InvokeAsync<string>("simulate", CancellationToken.None, run, profileJson, settingsJson, chunkCount, workers, sink);
        }
        catch (JSException) when (ct.IsCancellationRequested)
        {
            throw new OperationCanceledException(ct);
        }
        catch (JSException exception)
        {
            throw new SimEngineException(Reason(exception));
        }
    }

    public async Task<byte[]> ReviewAsync(byte[] rawFight, int playerId, IProgress<string>? progress)
    {
        var pool = await PoolAsync();
        using var sink = DotNetObjectReference.Create(new Sink(null, progress));
        try
        {
            return await pool.InvokeAsync<byte[]>("review", CancellationToken.None, rawFight, playerId, sink);
        }
        catch (JSException exception)
        {
            throw new SimEngineException(Reason(exception));
        }
    }

    public async Task<byte[]> ReviewFightAsync(string reportCode, int fightId, int playerId, string? accessToken, LogsCredentials? credentials,
        IProgress<string>? progress)
    {
        var pool = await PoolAsync();
        using var sink = DotNetObjectReference.Create(new Sink(null, progress));
        try
        {
            return await pool.InvokeAsync<byte[]>("reviewFight", CancellationToken.None, reportCode, fightId, playerId,
                accessToken ?? "", credentials?.ClientId ?? "", credentials?.ClientSecret ?? "", sink);
        }
        catch (JSException exception)
        {
            throw new SimEngineException(Reason(exception));
        }
    }

    public async Task<string> ImportFightAsync(byte[] wholeFight, int playerId, string profileJson, string settingsJson)
    {
        var pool = await PoolAsync();
        try
        {
            return await pool.InvokeAsync<string>("importFight", CancellationToken.None, wholeFight, playerId, profileJson, settingsJson);
        }
        catch (JSException exception)
        {
            throw new SimEngineException(Reason(exception));
        }
    }

    public async Task<string> ImportPartyFightAsync(string reportCode, int fightId, int playerId, string? accessToken, LogsCredentials? credentials,
        string profileJson, string settingsJson, IProgress<string>? progress)
    {
        var pool = await PoolAsync();
        using var sink = DotNetObjectReference.Create(new Sink(null, progress));
        try
        {
            return await pool.InvokeAsync<string>("importPartyFight", CancellationToken.None, reportCode, fightId, playerId,
                accessToken ?? "", credentials?.ClientId ?? "", credentials?.ClientSecret ?? "", profileJson, settingsJson, sink);
        }
        catch (JSException exception)
        {
            throw new SimEngineException(Reason(exception));
        }
    }

    public async Task<string> TraceFightAsync(string profileJson, string settingsJson)
    {
        var pool = await PoolAsync();
        try
        {
            return await pool.InvokeAsync<string>("traceFight", CancellationToken.None, profileJson, settingsJson);
        }
        catch (JSException exception)
        {
            throw new SimEngineException(Reason(exception));
        }
    }


    private static string Reason(JSException exception)
    {
        var line = exception.Message.Split('\n')[0].Trim();
        return line.StartsWith(ErrorPrefix, StringComparison.Ordinal) ? line[ErrorPrefix.Length..] : line;
    }

    public sealed class Sink(Func<int, TargetErrorMoments, int>? chunkDone, IProgress<string>? progress)
    {
        [JSInvokable]
        public int OnChunk(int chunk, long count, double mean, double squaredDeviationSum, double unmitigatedDamage, double seconds) =>
            chunkDone?.Invoke(chunk, new TargetErrorMoments(new DpsMoments(count, mean, squaredDeviationSum), unmitigatedDamage, seconds)) ?? -1;

        [JSInvokable]
        public void OnProgress(string text) => progress?.Report(text);
    }
}
