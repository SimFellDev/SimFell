# 0187. ReplayDriver replays a combat log through engine commands alone

Status: Accepted

## Context

- An enemy's arrival is known only from its first event in the log.
- A channel's stop is logged up to a few milliseconds into its server frame.
- Free dice replays one script many times on several threads.
- An engine hit between two of the log's enemy health readings lowers the health with no heal after it. Two readings
  can therefore show a heal.
- A later engine release can match a log hit until `ReplayOptions.HitEarlySeconds` after the log hit's time.
- Logged pulses fire at their log hits (`FireDefensiveProcs`).

## Decision

- `ReplayDriver` replays a combat log using only engine commands: cast, cancel, stop channel, enemy arise and demise, and
  external auras. In an exact replay every outcome and damage amount comes from the log through `LogOutcomeSource`, and
  `ReplayVerifier` compares each logged value with the engine's range for it: hits, damage, casts, cooldowns, periodic
  ticks, and the resources and tracked auras before each action.
- `ReplayDriver` sets `Hero.PulsesFollowLog`, so the hero's own chains for logged pulses stay off.
- `EnemyArise` is replayed `EnemyAriseLeadSeconds` earlier. `StopChannel` is replayed `ChannelStopLeadSeconds` before
  the frame's tick.
- `ReplayDriver.OrderOf` caches the `CommandOrder` once per script in a `ConditionalWeakTable`.
- On `EnemyHealth` the replay applies `HealedTo` when the health fraction rose over the previous logged reading.
- `DealUnmatchedLogHits` waits `ReplayOptions.HitEarlySeconds` after a log hit's time before dealing it. The dealt hit
  has the log's damage ID, target, amount and crit.
- An enemy the log has no arrival for is spawned and then made to demise (asleep), so it is never one of the enemies in
  combat.

## Code

- `src/FellowshipSim.Engine/Replay/ReplayDriver.cs`: `ReplayDriver`, `ReplayDriver.Run`, `ReplayDriver.OrderOf`,
  `ReplayDriver.Execute`, `ReplayDriver.DealUnmatchedLogHits`
