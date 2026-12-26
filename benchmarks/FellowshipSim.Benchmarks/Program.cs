using System.Diagnostics;
using BenchmarkDotNet.Configs;
using BenchmarkDotNet.Jobs;
using BenchmarkDotNet.Running;
using FellowshipSim.Benchmarks;
using FellowshipSim.Core.Engine;
using FellowshipSim.Engine.Replay;

const string CountersCommand = "counters";
const string SequenceCommand = "sequence";
const string ScaleCommand = "scale";
const string ScaleRunCommand = "scale-run";
const string ProfileCommand = "profile";
const string HeroCommand = "hero";
const string RankCommand = "rank";
const string JobOption = "--job";
const string JobShortOption = "-j";
const string DefaultProfileSeconds = "30";
const int ProfileSecondsArgument = 2;
const int FightsPerProfilePass = 10;
const int MicrosecondsPerMillisecond = 1000;

switch (args.FirstOrDefault())
{
    case CountersCommand:
        Counters.Run();
        return;
    case SequenceCommand:
        Counters.FightSequence(int.Parse(args.ElementAtOrDefault(1) ?? "1"));
        return;
    case ScaleCommand:
        Scaling.Run(args);
        return;
    case ScaleRunCommand:
        Scaling.RunChild(args);
        return;
    case ProfileCommand:
        Profile(args.ElementAtOrDefault(1) ?? Fight.SingleTargetWorkload, double.Parse(args.ElementAtOrDefault(ProfileSecondsArgument) ?? DefaultProfileSeconds, System.Globalization.CultureInfo.InvariantCulture));
        return;
    case RankCommand:
        await Rankings.RunAsync(args);
        return;
    case HeroCommand:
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

var config = args.Any(a => a is JobOption or JobShortOption)
    ? DefaultConfig.Instance
    : DefaultConfig.Instance.AddJob(Job.Default.WithGcServer(true).WithGcConcurrent(false));
BenchmarkSwitcher.FromTypes(types.ToArray()).Run(args, config);

static void FirstHero()
{
    _ = Fight.Build;
    var clock = Stopwatch.StartNew();
    Fight.NewHero();
    var first = clock.Elapsed.TotalMilliseconds;
    const int heroes = 1000;
    clock.Restart();
    for (var i = 0; i < heroes; i++) Fight.NewHero();
    Console.WriteLine($"first hero {first:F2} ms; next {heroes} heroes {clock.Elapsed.TotalMilliseconds / heroes * MicrosecondsPerMillisecond:F1} µs each");
}

static void Profile(string workload, double seconds)
{
    var clock = Stopwatch.StartNew();
    var fights = 0;
    if (Fight.MonteCarloWorkload(workload) is (int targets, bool idle))
    {
        var simulator = new MonteCarloSimulator(Fight.NewHero, Fight.Actions(idle));
        while (clock.Elapsed.TotalSeconds < seconds)
        {
            simulator.Run(Fight.Duration, iterations: FightsPerProfilePass, targetCount: targets, degreeOfParallelism: 1, seeds: Fight.Seeds);
            fights += FightsPerProfilePass;
        }
    }
    else if (workload == Fight.FreeDiceWorkload)
    {
        var script = ReplayScript.Load(FreeDiceBenchmarks.ScriptPath
            ?? throw new InvalidOperationException($"{FreeDiceBenchmarks.ScriptVariable} names no replay script"));
        while (clock.Elapsed.TotalSeconds < seconds)
        {
            FreeDiceBenchmarks.Run(script, Fight.Seeds[fights]);
            fights++;
        }
    }
    else
    {
        throw new ArgumentException($"Unknown profile workload '{workload}' (mc, mc8, mc-idle, mc8-idle or freedice)");
    }
    Console.WriteLine($"{workload}: {fights} fights in {clock.Elapsed.TotalSeconds:F1} s ({clock.Elapsed.TotalMilliseconds / fights:F2} ms per fight)");
}
