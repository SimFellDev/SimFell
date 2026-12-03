# 0141. SimChunks splits a sim into chunks that combine to the single-process result

Status: Accepted

## Context

The browser app runs a sim on web workers, each a .NET runtime of its own. A sim's fights therefore run in other
processes, and the chunks finish in any order and on any thread. The result has to equal `LocalSimEngine.SimulateAsync`'s.
An empty chunk has an infinite minimum and maximum, and the web JSON defaults refuse those numbers.

## Decision

- `SimChunks` splits one sim into chunks of fights (`MonteCarloSimulator.RunChunk`) for an engine that runs them in other
  processes, such as the browser app's workers. Each process runs some chunks, and `SimChunks.Combine` merges them all to
  the result `LocalSimEngine.SimulateAsync` gives. Chunks are JSON in `SimChunks.Json`.
- `SimChunks.Json` is the web defaults with `JsonNumberHandling.AllowNamedFloatingPointLiterals`.
- `SimChunks.Combine` merges the chunks in chunk order: every chunk, or for a sim to a target error only those up to the
  first that reaches it. It rolls the typical fight again as `MonteCarloSimulator.Run` does, so the result equals the
  single-process result.
- `SimChunkProgress` merges the chunks' fights in chunk order as `MonteCarloSimulator.Run` merges them, with chunks
  finishing in any order and on any thread. The merged fights give the sim's progress and, for a sim to a target error, the
  chunks of its result.
- `SimChunkProgress.ResultChunks` is every chunk, or the chunks up to the first at which the fights merged so far reach the
  target error.

## Code

- `src/FellowshipSim.Engine/SimChunks.cs`: `SimChunks`, `SimChunks.Json`, `SimChunks.Combine`
- `src/FellowshipSim.Engine/SimChunkProgress.cs`: `SimChunkProgress`, `SimChunkProgress.Add`, `SimChunkProgress.ResultChunks`
