# 0007. MonteCarloSimulator runs fights in chunks merged in chunk order

Status: Accepted

## Context

- A run gives the same totals to the last bit on any number of threads, and the same result when its chunks run in other
  processes, such as the browser app's web workers.
- Floating-point sums depend on their order. Rows met in a different order merge to a different list.
- An empty chunk's Min and Max are infinite.
- Building a hero is slow. A `Parallel.For` worker can start more than once per run.
- SimulationCraft checks its target error every 100 fights.

## Decision

- Fight i has seed first seed + i, so each fight's result is the same at every degree of parallelism.
- Each thread has its own hero and bound action list, reused across its fights, and its own running totals.
  `MonteCarloSimulator._idle` keeps the workers between runs.
- The constructor takes a `Func<Hero>` whose every call returns a new hero. The constructor builds the first hero, so an
  action naming no ability of the hero throws from the constructor.
- `MonteCarloSimulator.ChunkCount` splits a run into consecutive chunks of about 1% of the fights, at most
  `MaxProgressBatch`. A run to a `targetError` has chunks of at most `DpsMoments.TargetErrorMinimumFights`, so it checks its
  error that often.
- `MonteCarloSimulator.Run` merges the chunks' totals in chunk order, whatever thread ran them. A `targetError` above 0
  (percent of the mean DPS, or of external healing required in a tank's sim) makes `iterations` the maximum: the run ends
  after the first chunk in chunk order at which the fights so far reach it, at the same fight on any thread count. The
  result has every chunk, or those up to that chunk. A later chunk already fighting finishes and stays out of the result.
- `Run`'s progress receives the count of completed fights once per chunk. The counts only rise, and no two calls overlap.
  `MonteCarloSimulator.ProgressReporter` reports per chunk, because each report costs one interlocked add and one lock.
- `MonteCarloSimulator.RunChunk` fights one chunk exactly as `Run` would with the same arguments.
  `MonteCarloSimulator.Combine` merges the chunks of `RunChunk` in chunk order to `Run`'s result: every chunk of the run,
  or with a `targetError` those up to the first at which the fights so far reach it (`TargetErrorMoments.Reached`).
- Every member of `MonteCarloChunk` survives a JSON round trip to the last bit, with named floating-point literals allowed
  (`JsonNumberHandling.AllowNamedFloatingPointLiterals` in `SimChunks`).
- `MonteCarloChunk.ErrorMoments` holds the values `target_error` reads (`TargetErrorMoments`). A process merging chunks in
  order, such as the browser app's page, reads these alone.
- `HealthTally` rows, `MonteCarloChunk.HealthTotals` rows, `ReportTotals.Sources` and `ReportTotals.Auras` keep the order
  the fights first met them, so a run's chunks merge to the run's totals in the same order.

## Code

- `src/FellowshipSim.Core/Engine/MonteCarloSimulator.cs`: `MonteCarloSimulator` constructor, `MonteCarloSimulator._idle`,
  `MonteCarloSimulator.Run`, `MonteCarloSimulator.ChunkCount`, `MonteCarloSimulator.RunChunk`,
  `MonteCarloSimulator.Combine`, `MonteCarloSimulator.ProgressReporter`, `MonteCarloSimulator.MaxProgressBatch`
- `src/FellowshipSim.Core/Engine/MonteCarloChunk.cs`: `MonteCarloChunk`, `MonteCarloChunk.ErrorMoments`,
  `MonteCarloChunk.ReportTotals.Sources`, `MonteCarloChunk.ReportTotals.Auras`, `MonteCarloChunk.HealthTotals`
- `src/FellowshipSim.Core/Engine/HealthTally.cs`: `HealthTally`
- `src/FellowshipSim.Engine/SimChunks.cs`: `SimChunks`
