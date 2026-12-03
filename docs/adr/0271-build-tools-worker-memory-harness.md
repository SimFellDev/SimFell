# 0271. worker-memory.mjs runs a sim worker as the browser app does

Status: Accepted

## Context

`dotnet.js` has the build's fingerprint in its file name, and the page finds it through its import map. FellowshipLogs
returns events from a time in pages. A Windows path has a colon of its own.

## Decision

- `worker-memory.mjs` finds `dotnet.js` in `_framework` by regular expression.
- Its `saveFight` import copies the view before the save, as `sim/worker.js` does.
- It serves events from a time in pages of 10,000. Each page's next timestamp is that of the event after it, so events
  at that time are in both pages, as FellowshipLogs returns them.
- It selects events as `FellowshipLogsFromFight` in the tests does:
  - with a `sourceID`, events with that actor as source or target;
  - Debuffs or Buffs of Enemies, those auras on enemies;
  - Deaths of Enemies, enemy deaths;
  - Casts of Enemies, enemy casts and begincasts except melee swings (ability Attack);
  - a `filterExpression` of types, events of those types;
  - otherwise every event.
- A workload's player ID is after its last colon.

## Code

- `benchmarks/wasm/worker-memory.mjs`
