using System.Diagnostics;
using BenchmarkDotNet.Configs;
using BenchmarkDotNet.Jobs;
using BenchmarkDotNet.Running;
using FellowshipSim.Benchmarks;
using FellowshipSim.Core.Engine;
using FellowshipSim.Engine.Replay;

switch (args.FirstOrDefault())
{
    case "counters":
        Counters.Run();
        return;
    case "sequence":
        Counters.FightSequence(int.Parse(args.ElementAtOrDefault(1) ?? "1"));
        return;
    case "scale":
        Scaling.Run(args);
        return;
    case "scale-run":
        Scaling.RunChild(args);
        return;
    case "profile":
        Profile(args.ElementAtOrDefault(1) ?? "mc", double.Parse(args.ElementAtOrDefault(2) ?? "30", System.Globalization.CultureInfo.InvariantCulture));
        return;
    case "hero":
        FirstHero();
        return;
}

var types = new List<Type>
{
    typeof(MonteCarloBenchmarks), typeof(IdleMonteCarloBenchmarks), typeof(HeroBenchmarks), typeof(FreeDiceBenchmarks),
    typeof(AplDecisionBenchmarks), typeof(AuraBenchmarks), typeof(HasteAuraBenchmarks), typeof(HitBenchmarks), typeof(EventQueueBenchmarks),
};
if (FreeDiceBenchmarks.ScriptPath == null)
{
    Console.WriteLine($"{FreeDiceBenchmarks.ScriptVariable} names no replay script; the free-dice benchmark is skipped.");
    types.Remove(typeof(FreeDiceBenchmarks));
}

IConfig config = args.Any(a => a is "--job" or "-j")
    ? DefaultConfig.Instance
    : DefaultConfig.Instance.AddJob(Job.Default.WithGcServer(true).WithGcConcurrent(false));
BenchmarkSwitcher.FromTypes(types.ToArray()).Run(args, config);

static void FirstHero()
{
    _ = Fight.Build;
    var clock = Stopwatch.StartNew();
    Fight.NewHero();
    double first = clock.Elapsed.TotalMilliseconds;
    const int heroes = 1000;
    clock.Restart();
    for (int i = 0; i < heroes; i++) Fight.NewHero();
    Console.WriteLine($"first hero {first:F2} ms; next {heroes} heroes {clock.Elapsed.TotalMilliseconds / heroes * 1000:F1} µs each");
}

static void Profile(string workload, double seconds)
{
    var clock = Stopwatch.StartNew();
    int fights = 0;
    if (Fight.MonteCarloWorkload(workload) is (int targets, bool idle))
    {
        var simulator = new MonteCarloSimulator(Fight.NewHero, Fight.Actions(idle));
        while (clock.Elapsed.TotalSeconds < seconds)
        {
            simulator.Run(Fight.Duration, iterations: 10, targetCount: targets, degreeOfParallelism: 1);
            fights += 10;
        }
    }
    else if (workload == "freedice")
    {
        var script = ReplayScript.Load(FreeDiceBenchmarks.ScriptPath
            ?? throw new InvalidOperationException($"{FreeDiceBenchmarks.ScriptVariable} names no replay script"));
        while (clock.Elapsed.TotalSeconds < seconds)
        {
            FreeDiceBenchmarks.Run(script, seed: 1 + fights);
            fights++;
        }
    }
    else
    {
        throw new ArgumentException($"Unknown profile workload '{workload}' (mc, mc8, mc-idle, mc8-idle or freedice)");
    }
    Console.WriteLine($"{workload}: {fights} fights in {clock.Elapsed.TotalSeconds:F1} s ({clock.Elapsed.TotalMilliseconds / fights:F2} ms per fight)");
}
