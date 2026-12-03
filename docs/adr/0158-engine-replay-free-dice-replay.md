# 0158. Free dice replays a logged fight many times with the engine's own rolls

Status: Accepted

## Context

- A replay that follows the log's dice cannot show whether the log's real damage is a plausible outcome of the engine's
  random model. The spread of many runs' totals shows it.
- Free dice runs one script many times on several threads.
- Free dice lands a hit at its release, with no travel.
- Combat log WcTBrQNX46m9axqP fight 7 @ 87.646 (Aeona): a Time Shard cast at an enemy that dies 0.467 s later has no hit,
  and The Vehement's counter does not count it.
- Combat log 3ZFzwxmn4JaYqR12 fight 3 @ 43.322 (Aeona): The Vehement's eruption lands with Time Shard, 0.2 s after the
  cast in the log and at the cast in free dice. The next cast follows 1 ms later, so the cast's window has 6 enemies
  engaged and the log's eruption 23.
- Combat log 3ZFzwxmn4JaYqR12 fight 3 @ 17.29 (Xavian): Omnistrike's area in the engine holds 17 of the log's 20 enemies.
- A defensive proc fires at its log proof.

## Decision

- `FreeDiceReplay` replays the logged fight (casts, enemies, situational auras) many times while the engine rolls its own
  crits, procs and damage spread.
- `FreeDiceReplay.Run` runs in parallel across cores, each run with its own hero and engine. Run i uses seed
  `firstSeed` + i, so results do not depend on the thread count.
- `FreeDiceReplay.Run` builds one hero before `Parallel.For`, so the shared class catalog is set up before the threads
  start.
- `FreeDiceOutcomeSource.Engagements` and the other per-script tables are `ConditionalWeakTable`s built once per script.
- Each `FreeDiceOutcomeSource` builds its own `HitLedger`, so each run claims the log's damage groups afresh.
- Engagement windows: window i runs from cast i to cast i + 1, and window 0 also covers anything before the first cast.
- `FreeDiceOutcomeSource.SelectTargets` claims the log's group of the damage ID before it falls back to the engaged
  enemies, and strikes the group's enemies as `LogOutcomeSource.SelectTargets` strikes them.
- `FreeDiceOutcomeSource.ResolveHit` misses a hit the log shows landing nowhere, as `LogOutcomeSource.ResolveHit` does: an
  ID in `ReplayOptions.UnmatchedHitsMissIds` with no log hit of its ID on its target from `ReplayOptions.HitEarlySeconds`
  before to its late window after, or a hit at an enemy that dies in the log within `ReplayOptions.DefaultTravelSeconds`
  with no log hit of its ID from `HitEarlySeconds` before to the demise. The log's travel is the window.
- Each landing claims its log hit (`_landed`), so one log hit lands one cast.
- `FreeDiceOutcomeSource.LoggedHitWindowSeconds` is 0.1: the largest distance from now to a defensive proc's log hit.

## Code

- `src/FellowshipSim.Engine/Replay/FreeDiceReplay.cs`: `FreeDiceReplay.Run`
- `src/FellowshipSim.Engine/Replay/FreeDiceOutcomeSource.cs`: `FreeDiceOutcomeSource.Engagements`,
  `FreeDiceOutcomeSource.BuildEngagement`, `FreeDiceOutcomeSource.SelectTargets`, `FreeDiceOutcomeSource.ResolveHit`,
  `FreeDiceOutcomeSource.LoggedHitWindowSeconds`
