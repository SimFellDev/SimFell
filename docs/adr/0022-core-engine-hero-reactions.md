# 0022. The hero's reactions hold casts after a hold ends, and a replay has none

Status: Accepted

## Context

A player reacts to the end of a hold (a cast, a channel, the global cooldown) and to a proc's gain after a delay. A
replay casts at the log's times, so the log's casts have the player's reactions in them already.

## Decision

- `Reactions` has the hero's delays to cast once a hold ends (`HoldEnds`). It is null in a replay.
- `ProcReactionTime` is how long a proc's gain takes to reach the action lists (`Aura.Seen`). It is zero in a replay.
- `ReactionEndTime` is the time until which the hero still reacts to the last hold's end and casts nothing on the global
  cooldown.
- `InterruptChannel` is the player's choice to stop a channel (an action list's `interrupt_if`). The channel's hold ends
  now, so the reaction rolled for its full length (`HoldEnds`) is gone, and the next cast waits only for the global
  cooldown.

## Code

- `src/FellowshipSim.Core/Engine/SimulationContext.cs`: `SimulationContext.Reactions`,
  `SimulationContext.ProcReactionTime`, `SimulationContext.ReactionEndTime`, `SimulationContext.HoldEnds`,
  `SimulationContext.InterruptChannel`
