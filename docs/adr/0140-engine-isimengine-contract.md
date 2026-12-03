# 0140. ISimEngine arguments and results round-trip through JSON, and a refused request throws SimEngineException

Status: Accepted

## Context

`ISimEngine` is every call a frontend makes. `LocalSimEngine` runs it in-process, and FellowshipSim.Service's
`RemoteSimEngine` calls the engine server over HTTP. An implementation can call an engine server only when every
argument and result survives a JSON round trip with `JsonSerializerOptions.Web` (`SimEngineContractTests`).

## Decision

- Every argument and result of `ISimEngine` survives a JSON round trip with `JsonSerializerOptions.Web`.
- A request the engine refuses throws `SimEngineException` with the reason. A fight's import is the exception: it has its
  problem in its result.
- `ParseActionListAsync` throws `SimEngineException` for action list text outside the grammar.
- `ReviewAsync` takes a raw fight in the JSON FellowshipLogs downloads. A player missing from the fight, or a hero the
  replay has no support for, throws `SimEngineException`.
- `ImportFightAsync` reads a whole-fight file: UTF-8 JSON of every party member's events,
  `<report>_fight<N>.raw.json`. It writes the fight's dungeon, a `party_member` line for each other player and, for a hero
  of role tank or healer, the party's `incoming_hit` lines with `incoming_damage=true` (`Replay.FightImport`). A fight the
  readers cannot read, or a fight with no such player, gives `ImportedProfile.Problem` in place of an exception.
- `ImportedProfile.CurrentPatch` is true for a fight of the patch the engine models (`GamePatch.Current`), and true for a
  fight with no report start time.
- `SimulateAsync` reports completed fights to its progress. Cancelling its token stops the fights with an
  `OperationCanceledException`. An action list outside the grammar, or one naming an ability the hero does not have,
  throws `SimEngineException`.
- `TraceFightAsync` traces the first fight of a sim, seed `SimSettings.FirstSeed`, with every decision of the action list:
  the hero and enemies, each step's values and the cast. The trace is JSON in `SimChunks.Json`. An action list outside the
  grammar, or one naming an ability the hero does not have, throws `SimEngineException`.

## Code

- `src/FellowshipSim.Engine/ISimEngine.cs`: `ISimEngine`, `ISimEngine.ParseActionListAsync`, `ISimEngine.ReviewAsync`,
  `ISimEngine.ImportFightAsync`, `ISimEngine.SimulateAsync`, `ISimEngine.TraceFightAsync`
- `src/FellowshipSim.Engine/ImportedProfile.cs`: `ImportedProfile.CurrentPatch`
