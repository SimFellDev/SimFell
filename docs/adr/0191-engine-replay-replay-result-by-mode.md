# 0191. Replay result values by replay mode

Status: Accepted

## Context

A replay runs as an exact replay or as free dice (`ReplayOptions.FreeDiceSeed`). An exact replay pairs engine hits,
heals and hits taken with the log's. Free dice rolls its own outcomes and pairs nothing. `ReplayResult` holds both
modes' results, so several of its values have a meaning per mode.

## Decision

- `ReplayStep.Modeled` is false when the engine has no model of the step's ability, and the replay skips the step.
- `ReplayResult.EngineTotalDamage` is the sum of `HitPair.EngineAmount` in an exact replay and the damage dealt in free
  dice.
- `ReplayResult.DamageDealt` is `SimulationContext.TotalDamage` of the replay. In an exact replay it equals the log's
  total.
- `ReplayResult.LoggedHitsDealt` counts log hits no engine hit matched. The replay deals them through
  `SimulationContext.DealLoggedHit`.
- `ReplayResult.MissedHits` counts engine hits on a target dying in the log before they land. They deal no damage and
  raise no issue.
- `ReplayResult.Issues` has every issue the verifier reported, in the order reported, those before the first step
  included. `ReplayFindings.IssuesOf` reads it.
- `ReplayResult.HitsTaken` pairs each logged hit on the hero with the engine's result of it, in an exact replay.
- `ReplayResult.ExpectedOutcomes` is the sum of each hit's chances over the hits on the hero, in an exact replay and in
  free dice.
- `ReplayResult.Heals` lists each heal of the hero's in the engine with the log's heal paired with it, in an exact
  replay.
- `ReplayResult.AbsorbApplications` has the absorbs' applications in the replay: the hero's from the engine, and the
  log's of other casters on the hero.
- `ReplayResult.ExternalAbsorbed` is the amount each absorb of another caster on the hero took in the engine, by log ID.
  These amounts are the log's parts.

## Code

- `src/FellowshipSim.Engine/Replay/ReplayModel.cs`: `ReplayStep.Modeled`, `ReplayResult.EngineTotalDamage`,
  `ReplayResult.DamageDealt`, `ReplayResult.LoggedHitsDealt`, `ReplayResult.MissedHits`, `ReplayResult.Issues`,
  `ReplayResult.HitsTaken`, `ReplayResult.ExpectedOutcomes`, `ReplayResult.Heals`, `ReplayResult.AbsorbApplications`,
  `ReplayResult.ExternalAbsorbed`
- `src/FellowshipSim.Engine/Replay/ReplayFindings.cs`: `ReplayFindings.IssuesOf`
