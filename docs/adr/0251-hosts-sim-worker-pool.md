# 0251. The browser app runs sims and replays on a pool of runtime workers

Status: Accepted

## Context

The page has one thread. Each sim worker is a .NET runtime of its own, tens of MB each. A runtime's memory never
shrinks, so a worker that replayed a fight keeps the replay's peak (up to 2 GB for a long fight) for as long as it runs. A
worker has neither the page's import map nor the page's document.

## Decision

- `simPool.js` calls the sim workers for `SimWorkerPool.cs`. It starts one worker per core but the page's, from 1 to
  `MaxWorkers` (16), at the first sim or replay.
- `spawn` appends this script's build stamp (`?v=`) to `worker.js`'s address, so the worker is of the same build. It
  passes this build's `dotnet.js` address, resolved from the page's import map, as `?dotnet=`.
- `worker.js` imports that `dotnet.js`, and imports `fights.js` and `bundle.js` with the build stamp, so they are of the
  worker's build. It posts `'ready'` with its start time once it takes calls. Each reply has the call's id with its JSON
  or its error.
- `simulate` runs sim `runId`'s `chunkCount` chunks on up to `wanted` workers (all when null). A chunk goes to each worker
  as it frees up. The sink (a .NET object) hears `OnChunk(chunk, count, mean, m2, unmitigatedDamage, seconds)` as each
  chunk completes, and answers with the number of chunks of the result, since a sim to a target error ends at fewer. It
  resolves to the result's JSON; a cancelled run rejects with an `AbortError`.
- `worker.js` reads the chunk's `errorMoments`, the moments of the values `target_error` reads (DPS, or external healing
  required in a tank's sim), so the page merges them in chunk order without reading any chunk.
- The combine step runs on a worker of the sim's that still runs, because a worker that replayed a fight meanwhile has
  retired.
- A replay, a fight import and a party import each take the least busy worker. `retire` gives that worker no new calls
  and stops it once its calls are done; the next run starts another worker in its place. `importPartyFight` and
  `importFight` retire their worker as a replay does, because the worker read the whole fight or party file.
- In `saveFight` and `savePartyFight`, the view is on the runtime's memory for that call alone, so `worker.js` copies its
  bytes (`view.slice()`) before the save starts.

## Code

- `src/FellowshipSim.Web/wwwroot/sim/simPool.js`: `MaxWorkers`, `size`, `spawn`, `retire`, `release`, `simulate`,
  `reviewFight`, `review`, `importPartyFight`, `importFight`
- `src/FellowshipSim.Web/wwwroot/sim/worker.js`: `saveFight`, `savePartyFight`, the `'chunk'` call
