# 0190. Scope of the replay script's observations of hits taken, heals and absorbs

Status: Accepted

## Context

A tank's or a healer's replay compares the hero's hits taken, heals, absorbs and health with the log's. Each list of
`ReplayObservations` holds the log's events of one kind, limited to the events with the player in a given role. Hits on
the player from another player differ from enemy hits, and the hero's own member effects are a list of their own.

## Decision

- `ReplayObservations.HitsTaken` has each hit on the player from an actor other than a player.
- `ReplayObservations.HitsFromPlayers` has each hit on the player from a player, the hero's own member effects aside.
  The script has them in `hits_taken` with `from_player`, and `ReplayScript.FromJson` moves them to this list.
- `ReplayObservations.Heals` has each heal the player cast and each heal on the player.
- `ReplayObservations.Absorbs` has each absorb's application, refresh and removal with the player as caster or target.
  `ReplayResult.LogAbsorbs` has the same events in the result.
- `ReplayObservations.Absorbed` has each part of a hit taken by an absorb with the player as caster or target.
  `ReplayResult.LogAbsorbed` has the same events in the result.
- `ReplayObservations.SelfDamage` has each party member's damage on itself from the hero's member effect IDs, and is
  null for a hero with none. `ReplayResult.LogSelfDamage` has the same damage in the result.
- `ReplayResult.HealthReadings` compares the hero's health in the log with the engine's, at each hit and heal of
  another's with a health reading.

## Code

- `src/FellowshipSim.Engine/Replay/ReplayScript.cs`: `ReplayObservations.HitsTaken`,
  `ReplayObservations.HitsFromPlayers`, `ReplayObservations.Heals`, `ReplayObservations.Absorbs`,
  `ReplayObservations.Absorbed`, `ReplayObservations.SelfDamage`, `ReplayScript.FromJson`
- `src/FellowshipSim.Engine/Replay/ReplayModel.cs`: `ReplayResult.LogAbsorbs`, `ReplayResult.LogAbsorbed`,
  `ReplayResult.LogSelfDamage`, `ReplayResult.HealthReadings`
