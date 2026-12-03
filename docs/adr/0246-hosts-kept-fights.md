# 0246. The browser keeps fights on disk for the sim workers alone

Status: Accepted

## Context

A replay or an import of a fight downloaded from FellowshipLogs costs FellowshipLogs points. A fight in the page's memory
stays there for the page's life. An earlier build kept a fight's text as a string.

## Decision

- The sim workers keep each player's raw fight and each fight's party file as downloaded, UTF-8 JSON, in the IndexedDB
  database `simfell-fights`, on disk. The page never loads them, so a fight is in memory only in the worker that replays
  it.
- The time each fight was saved is in the separate `Saved` store, so keeping the newest `Kept` (5) never reads the fights.
- `read` returns a fight's raw events as UTF-8 JSON (a `Uint8Array`), or null when the browser does not keep it. `bytes`
  converts a fight kept as a string to UTF-8 bytes.
- A fight the browser keeps (key `reportCode_fightN_pP`) replays from the kept copy and costs no FellowshipLogs points; any
  other is downloaded and kept. A party file the browser keeps (key `reportCode_fightN`) imports from the kept copy the
  same way.
- `importPartyFight` downloads a fight's party file on a worker and imports player `playerId` there with the profile (a
  `SimcProfile`'s and a `SimSettings`' JSON), so the party file never reaches the page. It resolves to the
  `ImportedProfile`'s JSON. `importFight` imports the same profile from a whole-fight file's UTF-8 JSON (a `Uint8Array`).

## Code

- `src/FellowshipSim.Web/wwwroot/sim/fights.js`: `read`, `bytes`, `save`, `key`, `partyKey`, `Kept`
- `src/FellowshipSim.Web/wwwroot/sim/worker.js`: the `'reviewFight'` and `'importPartyFight'` calls
- `src/FellowshipSim.Web/wwwroot/sim/simPool.js`: `importPartyFight`, `importFight`
