using System.Net;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices.JavaScript;
using System.Text;
using System.Text.Json;
using FellowshipSim.Core.Dungeons;
using FellowshipSim.Engine;
using FellowshipSim.Engine.Replay;
using FellowshipSim.Logs;

namespace FellowshipSim.Web;

public static partial class WorkerMeasures
{
    [JSExport]
    public static string Memory()
    {
        long heap = GC.GetTotalMemory(forceFullCollection: true);
        return JsonSerializer.Serialize(new { heap, collections = GC.CollectionCount(0) });
    }

    [JSExport]
    public static int ChunkCount(string settingsJson) => SimChunks.Count(JsonSerializer.Deserialize<SimSettings>(settingsJson, SimChunks.Json)!);

    [JSExport]
    public static string DefaultDungeon() => JsonSerializer.Serialize(DefaultDungeons.Default, SimChunks.Json);

    [JSExport]
    public static Task<JSObject> ReviewFight(string reportCode, int fightId, int playerId) =>
        SimWorker.ReviewFight(FellowshipLogsClient.ForUser(new HttpClient(new FromScript()), "token"), reportCode, fightId, playerId,
            new Progress<string>());

    [JSExport]
    public static int BuildScript(byte[] rawFight, int playerId) => ReplayScriptBuilder.Build(new RawFightHolder(rawFight), playerId).Length;

    [JSExport]
    public static string StaticConstructors()
    {
        var own = typeof(WorkerMeasures).Assembly;
        string prefix = own.GetName().Name!.Split('.')[0] + ".";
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

        int types = 0;
        var failures = new List<object>();
        foreach (var type in assemblies.Values.SelectMany(a => a.GetTypes()).Where(t => !t.ContainsGenericParameters))
        {
            types++;
            try
            {
                RuntimeHelpers.RunClassConstructor(type.TypeHandle);
            }
            catch (Exception e)
            {
                failures.Add(new { type = type.FullName, error = (e.InnerException ?? e).Message });
            }
        }
        return JsonSerializer.Serialize(new { assemblies = assemblies.Keys.Order(), types, failures });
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
