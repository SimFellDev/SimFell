using System.Diagnostics;
using System.Net;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices.JavaScript;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using FellowshipSim.Core.Dungeons;
using FellowshipSim.Engine;
using FellowshipSim.Engine.Ranking;
using FellowshipSim.Engine.Replay;
using FellowshipSim.Logs;

namespace FellowshipSim.Web;

public static partial class WorkerMeasures
{
    private sealed record MemoryMeasure([property: JsonPropertyName("heap")] long Heap, [property: JsonPropertyName("collections")] int Collections);

    private sealed record ConstructorFailure([property: JsonPropertyName("type")] string? Type, [property: JsonPropertyName("error")] string Error);

    private sealed record ConstructorReport(
        [property: JsonPropertyName("assemblies")] IEnumerable<string> Assemblies,
        [property: JsonPropertyName("types")] int Types,
        [property: JsonPropertyName("failures")] List<ConstructorFailure> Failures);

    [JSExport]
    public static string Memory()
    {
        var heap = GC.GetTotalMemory(forceFullCollection: true);
        return JsonSerializer.Serialize(new MemoryMeasure(heap, GC.CollectionCount(0)));
    }

    [JSExport]
    public static int ChunkCount(string settingsJson) => SimChunks.Count(JsonSerializer.Deserialize<SimSettings>(settingsJson, SimChunks.Json)!);

    [JSExport]
    public static string DefaultDungeon() => JsonSerializer.Serialize(DefaultDungeons.Default, SimChunks.Json);

    [JSExport]
    public static Task<JSObject> ReviewFight(string reportCode, int fightId, int playerId) =>
        SimWorker.ReviewFight(FellowshipLogsClient.ForUser(new HttpClient(new FromScript()), "token"), reportCode, fightId, playerId,
            new Progress<string>());

    internal static ISimEngine? PageEngine { get; set; }

    [JSExport]
    public static async Task<string> Rank(string requestJson, int cancelAfterMs)
    {
        var engine = PageEngine ?? throw new InvalidOperationException("A ranking runs on the page, not on a worker.");
        var request = JsonSerializer.Deserialize<RankRequest>(requestJson, SimChunks.Json)!;
        using var cancel = new CancellationTokenSource();
        var clock = Stopwatch.StartNew();
        double? cancelled = null;
        cancel.Token.Register(() => cancelled = clock.Elapsed.TotalSeconds);
        if (cancelAfterMs > 0) cancel.CancelAfter(cancelAfterMs);
        RankResult? result = null;
        string? error = null;
        try
        {
            result = await engine.RankAsync(request, ct: cancel.Token);
        }
        catch (Exception exception)
        {
            error = $"{exception.GetType().Name}: {exception.Message}";
        }
        var seconds = clock.Elapsed.TotalSeconds;
        return JsonSerializer.Serialize(new RankMeasureReply(result, error, seconds, seconds - cancelled), SimChunks.Json);
    }

    [JSExport]
    public static int BuildScript(byte[] rawFight, int playerId) => ReplayScriptBuilder.Build(new RawFightHolder(rawFight), playerId).Length;

    [JSExport]
    public static string StaticConstructors()
    {
        var own = typeof(WorkerMeasures).Assembly;
        var prefix = own.GetName().Name!.Split('.')[0] + ".";
        var assemblies = new Dictionary<string, Assembly>();
        var pending = new Queue<Assembly>([own]);
        while (pending.TryDequeue(out var assembly))
        {
            if (!assemblies.TryAdd(assembly.GetName().Name!, assembly)) continue;
            foreach (var reference in assembly.GetReferencedAssemblies().Where(r => r.Name!.StartsWith(prefix, StringComparison.Ordinal)))
            {
                pending.Enqueue(Assembly.Load(reference));
            }
        }

        var types = 0;
        var failures = new List<ConstructorFailure>();
        foreach (var type in assemblies.Values.SelectMany(a => a.GetTypes()).Where(t => !t.ContainsGenericParameters))
        {
            types++;
            try
            {
                RuntimeHelpers.RunClassConstructor(type.TypeHandle);
            }
            catch (Exception exception)
            {
                failures.Add(new ConstructorFailure(type.FullName, (exception.InnerException ?? exception).Message));
            }
        }
        return JsonSerializer.Serialize(new ConstructorReport(assemblies.Keys.Order(), types, failures));
    }

    [JSImport("answer", "workerMeasures")]
    private static partial string Answer(string query);

    private sealed class FromScript : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct) =>
            new(HttpStatusCode.OK)
            {
                Content = new StringContent(Answer(await request.Content!.ReadAsStringAsync(ct)), Encoding.UTF8, "application/json"),
            };
    }
}
