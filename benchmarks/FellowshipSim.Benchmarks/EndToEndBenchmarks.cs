using BenchmarkDotNet.Attributes;
using FellowshipSim.Core.APL;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Engine;
using FellowshipSim.Engine.Replay;

namespace FellowshipSim.Benchmarks;

[MemoryDiagnoser]
public class MonteCarloBenchmarks
{
    private const int Fights = 10;
    private const int Threads = 8;
    private const int ParallelFights = 80;

    private readonly MonteCarloSimulator[] _simulators = new MonteCarloSimulator[Fights];
    private MonteCarloSimulator _parallel = null!;
    private AplActionLists _actions = null!;

    [Params(1, 8)]
    public int Targets { get; set; }

    [GlobalSetup]
    public void GlobalSetup()
    {
        _actions = Fight.Actions();
        _parallel = new MonteCarloSimulator(Fight.NewHero, _actions);
        _parallel.Run(Fight.Duration, ParallelFights, Targets, degreeOfParallelism: Threads, seeds: Fight.Seeds);
    }

    [IterationSetup]
    public void IterationSetup()
    {
        for (var i = 0; i < Fights; i++) _simulators[i] = new MonteCarloSimulator(Fight.NewHero, _actions);
    }

    [Benchmark]
    [InvocationCount(1)]
    public double MonteCarloFight() =>
        _simulators[0].Run(Fight.Duration, iterations: 1, targetCount: Targets, degreeOfParallelism: 1, seeds: Fight.Seeds).TotalMeanDamage;

    [Benchmark(OperationsPerInvoke = Fights)]
    [InvocationCount(1)]
    public double TenFightsNewHeroes()
    {
        var damage = 0.0;
        foreach (var simulator in _simulators)
        {
            damage += simulator.Run(Fight.Duration, iterations: 1, targetCount: Targets, degreeOfParallelism: 1, seeds: Fight.Seeds).TotalMeanDamage;
        }
        return damage;
    }

    [Benchmark(OperationsPerInvoke = Fights)]
    [InvocationCount(1)]
    public double TenFightsOneHero() =>
        _simulators[0].Run(Fight.Duration, iterations: Fights, targetCount: Targets, degreeOfParallelism: 1, seeds: Fight.Seeds).TotalMeanDamage;

    [Benchmark(OperationsPerInvoke = ParallelFights)]
    [InvocationCount(1)]
    public double EightyFightsEightThreads() =>
        _parallel.Run(Fight.Duration, ParallelFights, Targets, degreeOfParallelism: Threads, seeds: Fight.Seeds).TotalMeanDamage;
}

[MemoryDiagnoser]
public class IdleMonteCarloBenchmarks
{
    private const int Fights = 10;
    private MonteCarloSimulator _simulator = null!;

    [Params(1, 8)]
    public int Targets { get; set; }

    [IterationSetup]
    public void IterationSetup() => _simulator = new MonteCarloSimulator(Fight.NewHero, Fight.IdleActions());

    [Benchmark(OperationsPerInvoke = Fights)]
    [InvocationCount(1)]
    public double TenFightsOneHero() =>
        _simulator.Run(Fight.Duration, iterations: Fights, targetCount: Targets, degreeOfParallelism: 1, seeds: Fight.Seeds).TotalMeanDamage;
}

[MemoryDiagnoser]
public class HeroBenchmarks
{
    [Benchmark]
    public Hero ImportHero() => Fight.NewHero();
}

[MemoryDiagnoser]
public class FreeDiceBenchmarks
{
    public const string ScriptVariable = "SIMFELL_BENCH_REPLAY";

    public static string? ScriptPath =>
        Environment.GetEnvironmentVariable(ScriptVariable) is { Length: > 0 } path && File.Exists(path) ? path : null;

    private ReplayScript _script = null!;

    [GlobalSetup]
    public void GlobalSetup()
    {
        _script = ReplayScript.Load(ScriptPath ?? throw new InvalidOperationException($"{ScriptVariable} names no file"));
        _ = ReplayDriver.CreateHero(_script);
    }

    [Benchmark]
    public double FreeDiceRun() => Run(_script, Fight.Seeds[0]);

    public static double Run(ReplayScript script, FightSeed seed)
    {
        var hero = ReplayDriver.CreateHero(script);
        var options = new ReplayOptions { FreeDiceSeed = seed, StopOnFirstFailure = false, ForceCasts = true };
        return new ReplayDriver(hero, script, options).Run().EngineTotalDamage;
    }
}
