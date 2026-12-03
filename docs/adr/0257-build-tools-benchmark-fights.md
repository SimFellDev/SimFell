# 0257. Benchmark fights start from a known hero state

Status: Accepted

## Context

Before commit 02e1759, a fight that followed another on the same hero started from the earlier fight's state and dealt
less than half the damage. The first hero created sets up the shared class catalog. A hasted timer update reschedules
the timer and leaves its old event cancelled in the queue. Hits trigger procs. BenchmarkDotNet runs benchmarks from a
build in a subfolder of the program's folder.

With the runtime's call-counting delay, a fight's rarely run code keeps compiling new methods, and each compilation
postpones the tier-up of the fight loop: 2,000 fights took 6 s on one core, against 2.4 s with `CallCountingDelayMs=0`.

## Decision

- `Counters.FightSequence` runs fights one after another on one hero, as a Monte Carlo run does. A fight that follows
  another does the same work as the first. It runs with `degreeOfParallelism` 1 because the simulator builds one hero,
  the shared hero created beforehand.
- `Counters` subtracts 1 from the `OnDamageDealt` subscriber count for the tally's own handler.
- `MonteCarloBenchmarks`: only `MonteCarloFight` and `TenFightsNewHeroes` compare commits before and after 02e1759. The
  first three benchmarks run on one thread. `EightyFightsEightThreads` runs 80 fights on 8 threads, one hero each, with
  time per fight. Heroes are built before the measurement.
- `FreeDiceBenchmarks` creates one hero in `GlobalSetup` before measuring.
- `FellowshipSim.Benchmarks.csproj` sets `CallCountingDelayMs=0`, so hot methods move to tier 1 without the delay.
- `Fight.FixturePath` searches parent folders for `Fixtures`: next to the program, else in the repository (the
  benchmark's `Fixtures` folder or the test fixtures).
- A job given on the command line (`--job dry`) replaces the benchmarks' server, non-concurrent GC config.
- `AuraBenchmarks` auras have no haste, so the hero's state is the same after each operation. Each operation includes
  the cooldown advance on every aura change and the rebuilt stat folds.
- `HasteAuraBenchmarks` and `HitBenchmarks` start each iteration from a new hero.

## Code

- `benchmarks/FellowshipSim.Benchmarks/Counters.cs`: `Counters.FightSequence`, `Counters.Tally`
- `benchmarks/FellowshipSim.Benchmarks/EndToEndBenchmarks.cs`: `MonteCarloBenchmarks`, `FreeDiceBenchmarks`
- `benchmarks/FellowshipSim.Benchmarks/FellowshipSim.Benchmarks.csproj`
- `benchmarks/FellowshipSim.Benchmarks/Fight.cs`: `Fight.FixturePath`
- `benchmarks/FellowshipSim.Benchmarks/Program.cs`
- `benchmarks/FellowshipSim.Benchmarks/StageBenchmarks.cs`: `AuraBenchmarks`, `HasteAuraBenchmarks`, `HitBenchmarks`
