#:package Microsoft.Diagnostics.Tracing.TraceEvent
#:property PublishAot=false

using Microsoft.Diagnostics.Tracing;
using Microsoft.Diagnostics.Tracing.Etlx;
using Microsoft.Diagnostics.Tracing.Parsers.Clr;

if (args.Length < 1)
{
    Console.WriteLine("usage: dotnet run TraceSummary.cs -- <trace.nettrace> [top]");
    return;
}
const int DefaultTop = 20;
const int EngineMethodRowsPerTopRow = 2;
const double BytesPerMegabyte = 1048576.0;
const double PercentPerFraction = 100.0;
const string EngineNamespacePrefix = "FellowshipSim.";
const string SampleProfilerProvider = "Microsoft-DotNETCore-SampleProfiler";
const string ThreadSampleEvent = "Thread/Sample";
var top = args.Length > 1 ? int.Parse(args[1]) : DefaultTop;

StageSpec[] stages =
[
    new("Casting", ["AplAction.Execute", "SimulationContext.BeginCast", "SimulationContext.FinishCast", "Ability.ResolveCast"]),
    new("A: action list", ["FellowshipSim.Core.APL."]),
    new("B: auras, stats, cooldowns", ["AuraContainer", "CooldownState", "ModifierFold", "HastedTimer.Update", "Hero.CooldownRate", "Hero.AdvanceCooldowns",
        "Hero.GetHaste", "Hero.CritChance", "Hero.PrimaryAttribute", "Hero.Expertise", "Hero.DamageScale", "Hero.CritMultiplier", "Hero.SpiritPercent"]),
    new("C: hit pipeline", ["SimulationContext.ApplyDamage", "<ApplyDamage>", "Ability.DealDamage", "<DealDamage>", "Ability.DealAoeDamage",
        "Hero.TriggerDamageDealt", "OutcomeSource.ResolveHit", "OutcomeSource.Land", "Ability.BaseDamage",
        "(class FellowshipSim.Core.Domain.DamageContext)"]),
    new("D: event queue", ["SimulationKernel.", "PriorityQueue", "ScheduledEvent", "HastedTimer.Reschedule", "HastedTimer.Start",
        "PeriodicEffect.Begin(", "PeriodicEffect.BeginHasted("]),
    new("Replay driver", ["FellowshipSim.Logs."]),
];

var etlx = TraceLog.CreateFromEventPipeDataFile(args[0]);
using var log = new TraceLog(etlx);

var allocated = new Dictionary<string, long>();
var allocatedAt = new Dictionary<string, long>();
var allocatedTotal = 0L;
var inclusive = new long[stages.Length];
var innermost = new long[stages.Length];
var leaf = new Dictionary<string, long>();
var methodInclusive = new Dictionary<string, long>();
var engineSamples = 0L;

foreach (var traceEvent in log.Events)
{
    if (traceEvent is GCAllocationTickTraceData tick)
    {
        var type = tick.TypeName ?? "?";
        allocated[type] = allocated.GetValueOrDefault(type) + tick.AllocationAmount64;
        allocatedTotal += tick.AllocationAmount64;
        string? site = null;
        for (var frame = traceEvent.CallStack(); frame != null && site == null; frame = frame.Caller)
        {
            var method = frame.CodeAddress.FullMethodName;
            if (method != null && method.Contains(EngineNamespacePrefix)) site = method;
        }
        var key = $"{type}  <-  {site ?? "?"}";
        allocatedAt[key] = allocatedAt.GetValueOrDefault(key) + tick.AllocationAmount64;
        continue;
    }
    if (traceEvent.ProviderName != SampleProfilerProvider || traceEvent.EventName != ThreadSampleEvent) continue;

    var frames = new List<string>();
    for (var frame = traceEvent.CallStack(); frame != null; frame = frame.Caller)
    {
        frames.Add(frame.CodeAddress.FullMethodName ?? frame.CodeAddress.ModuleName ?? "?");
    }
    if (!frames.Any(f => f.Contains(EngineNamespacePrefix))) continue;
    engineSamples++;
    leaf[frames[0]] = leaf.GetValueOrDefault(frames[0]) + 1;
    foreach (var method in frames.Distinct()) methodInclusive[method] = methodInclusive.GetValueOrDefault(method) + 1;

    var attributed = false;
    var seen = new bool[stages.Length];
    foreach (var frame in frames)
    {
        for (var s = 0; s < stages.Length; s++)
        {
            if (!stages[s].Patterns.Any(frame.Contains)) continue;
            if (!attributed) { innermost[s]++; attributed = true; }
            seen[s] = true;
        }
    }
    for (var s = 0; s < stages.Length; s++) if (seen[s]) inclusive[s]++;
}

Console.WriteLine($"Allocations: {allocatedTotal / BytesPerMegabyte:N0} MB sampled");
foreach (var (type, bytes) in allocated.OrderByDescending(kv => kv.Value).Take(top))
{
    Console.WriteLine($"  {bytes * PercentPerFraction / Math.Max(1, allocatedTotal),5:F1}%  {bytes / BytesPerMegabyte,8:N1} MB  {type}");
}

Console.WriteLine();
Console.WriteLine("Allocations by type and the engine method allocating it:");
foreach (var (key, bytes) in allocatedAt.OrderByDescending(kv => kv.Value).Take(top))
{
    Console.WriteLine($"  {bytes * PercentPerFraction / Math.Max(1, allocatedTotal),5:F1}%  {key}");
}

Console.WriteLine();
Console.WriteLine($"CPU:{engineSamples} samples on the engine thread");
Console.WriteLine("  stage                          inclusive  innermost");
for (var s = 0; s < stages.Length; s++)
{
    Console.WriteLine($"  {stages[s].Stage,-30} {inclusive[s] * PercentPerFraction / Math.Max(1, engineSamples),8:F1}%  {innermost[s] * PercentPerFraction /Math.Max(1, engineSamples),8:F1}%");
}
var none = engineSamples - innermost.Sum();
Console.WriteLine($"  {"(no stage)",-30} {"",9}  {none * PercentPerFraction /Math.Max(1, engineSamples),8:F1}%");

Console.WriteLine();
Console.WriteLine("Top methods by own samples:");
foreach (var (method, samples) in leaf.OrderByDescending(kv => kv.Value).Take(top))
{
    Console.WriteLine($"  {samples * PercentPerFraction /Math.Max(1, engineSamples),5:F1}%  {method}");
}

Console.WriteLine();
Console.WriteLine("Top engine methods by inclusive samples:");
foreach (var (method, samples) in methodInclusive.Where(kv => kv.Key.Contains(EngineNamespacePrefix)).OrderByDescending(kv => kv.Value).Take(top * EngineMethodRowsPerTopRow))
{
    Console.WriteLine($"  {samples * PercentPerFraction / Math.Max(1, engineSamples),5:F1}%  {method}");
}

internal readonly record struct StageSpec(string Stage, string[] Patterns);
