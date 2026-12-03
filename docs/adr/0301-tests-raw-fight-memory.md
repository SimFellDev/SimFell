# 0301. RawFightMemoryTests caps a replay script build's allocation on two long fights

Status: Accepted

## Context

- The browser app's worker has 2 GB for everything.
- The test's two long fights are the 26-minute Cithrel's Fall of report T2qLPpmMkrAtJ9B1 (fight 18, its Elarion,
  player 4) and the 30-minute Wraithtide Vault of report rf7qpV3tATCx86hN (fight 6, its Tariq, player 83).

## Decision

- `RawFightMemoryTests` builds the replay script of each of the two fights from its UTF-8 JSON, read in place.
- `RawFightMemoryTests.ScriptBuildBudget` is 64 MB: the most a build allocates beyond the raw fight's bytes and the
  script's own UTF-8.
- With a fight not in data/fights the test does nothing.

## Code

- `tests/FellowshipSim.Tests/RawFightMemoryTests.cs`: `RawFightMemoryTests`, `RawFightMemoryTests.ScriptBuildBudget`
