# 0255. WorkerSimEngine runs sims and replays on sim workers off the page's thread

Status: Accepted

## Context

The page has one thread. Each sim worker (`sim/worker.js`) is a .NET runtime of its own, started from the app's
assemblies without the page.

## Decision

- `WorkerSimEngine` runs heroes, the action-list grammar and checks on the page (`LocalSimEngine`), and sims, replays and
  fight imports on the sim workers (`SimWorkerPool`). A sim's result is the same as `LocalSimEngine`'s to the last bit.
- `SimWorker` has the calls a sim worker runs: sim chunks and replay reviews.
- `SimWorkerPool.SimulateAsync` runs `chunkCount` chunks on up to `workers` workers (all when null). The `chunkDone`
  callback returns the result's chunk count, and a smaller number ends the sim at that count.
- `Program` sets the sim thread default: a sim's threads are the sim workers (one per core but the page's), and a new sim
  has half the cores (`SimThreads.Default = min(Available, HalfOf(cores))`).
- `WorkerMeasures` has the measures `benchmarks/wasm/worker-memory.mjs` takes on a worker's runtime in Node: managed
  heap, collections, chunk count, default dungeon, a replay script built alone, and a first replay with FellowshipLogs
  answers from the script. `WorkerMeasures.StaticConstructors` is for `tests/wasm/static-constructors.mjs`, run on a Debug
  build's runtime in headless Chrome.

## Code

- `src/FellowshipSim.Web/WorkerSimEngine.cs`: `WorkerSimEngine`
- `src/FellowshipSim.Web/SimWorker.cs`: `SimWorker`
- `src/FellowshipSim.Web/SimWorkerPool.cs`: `SimWorkerPool.SimulateAsync`
- `src/FellowshipSim.Web/Program.cs`
- `src/FellowshipSim.Web/WorkerMeasures.cs`: `WorkerMeasures`, `WorkerMeasures.StaticConstructors`
