# 0006. Casting follows the server's frame order and a replay's log

Status: Accepted

## Context

- The server activates a player's ability from the client's request or its ability queue before the frame's timers:
  client RPCs and actor ticks, then the timers. An ability's end in the frame's timers flushes the queue: a tick's
  execution, or a cast's completion or a channel's end right before. `Heroes/Rime/NOTES.md` has the binary addresses and
  the measures.
- Combat logs show channel ticks one server frame after the channel starts, while the channel still ends on time:
  Freezing Torrent at 34.229 then 34.264, and at 49.522 then 49.557; Chronoshift at 24.012 then 24.045.
- Combat logs of 10 Rime logs show instants cast after a cancelled Frost Bolt, inside its global cooldown.
- A replay casts at the log's times, and a log's timestamps have server-frame and latency slack.

## Decision

- `BeginCast` opens a new `AbilityActivation` unless a tick is executing or the last cast completion or channel end is
  within `AbilityQueueWindowSeconds`. `AbilityActivation` numbers the ability activation running before the frame's
  timers, 0 when none. A haste change in it re-arms a damage over time's period with the time left measured from the
  frame before (`HastedTimer`).
- `AbilityQueueWindowSeconds` is how long after a cast's completion or a channel's end a cast still comes from the
  ability queue that end flushed, in the same server frame. A replay sets it to the spread of a frame's events in the log.
- `GlobalCooldownToleranceSeconds` is how early an ability may come off the global cooldown. A replay sets it for
  server-frame and latency slack.
- `BeginCast` with `force` casts an ability not ready (cooldown, resources, global cooldown). A replay uses it to follow
  the log 1:1. A missing cooldown charge is granted, so the cast still starts its cooldown.
- `BeginChannel` passes `PeriodicEffect.ServerFrameSeconds` as `tickDelaySeconds`.
- `CancelCast` frees the global cooldown the cast started.
- `PreviousGcdCast` is the ability of the last cast started on the global cooldown (`prev_gcd.<ability>` in action
  lists). A cast with `Ability.IgnoresGcd` leaves it unchanged.

## Code

- `src/FellowshipSim.Core/Engine/SimulationContext.cs`: `SimulationContext.BeginCast`, `SimulationContext.Activate`,
  `SimulationContext.AbilityActivation`, `SimulationContext.AbilityQueueWindowSeconds`,
  `SimulationContext.GlobalCooldownToleranceSeconds`, `SimulationContext.PreviousGcdCast`
- `src/FellowshipSim.Core/Engine/SimulationContext.cs`: `SimulationContext.BeginChannel`, `SimulationContext.CancelCast`
