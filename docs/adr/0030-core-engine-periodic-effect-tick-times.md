# 0030. A periodic effect with a damage log ID asks IOutcomeSource.TickAt for each tick's time

Status: Accepted

## Context

A replay places each tick of a damage over time at the log's time. A simulation keeps the engine's schedule. Both run
the same `PeriodicEffect` code.

## Decision

- `PeriodicEffect` with a `DamageLogId` asks `IOutcomeSource.TickAt` for each tick's firing time once the previous tick
  has fired. A simulation answers with the engine's own time, so its ticks keep the schedule of an effect with no damage
  log ID.
- `PeriodicEffect.DamageLogId` is the damage ID of the tick hits. 0 is an effect with no damage of its own, such as a
  resource gain.
- `PeriodicEffect.Target` is the enemy every tick hits. Null is a pulse on every enemy in the effect's area.
- `PeriodicEffect.LastTickTime` is the start time until the first tick fires.
- `TickRequest.Fraction` is the tick's fraction of a full tick. It is below 1 for a partial final tick.
- `PeriodicEffect.TickPredicted` gives the engine's predicted time of each tick with a damage log ID. For
  `PeriodicEffect.Begin` it is the previous tick's time plus the period. For `PeriodicEffect.BeginHasted` it is the fire
  time of the tick's `HastedTimer`, started at the previous tick.
- `PeriodicEffect.Begin`: `tickDelaySeconds` delays every tick after its scheduled time, to the end at the latest. Tick
  counts and the partial final tick's fraction follow the schedule. `minPartialSeconds` is the shortest leftover giving
  a partial final tick.
- `PeriodicEffect.BeginSlots` schedules the events of a `Begin` effect with a damage log ID in the same order as one
  without, each moved to the time `IOutcomeSource.TickAt` gives once the tick before it has fired.
- `PeriodicEffect` keeps these ticks in firing order. A tick's scheduled event is `_events[tick - _slotOffset]`, the
  tick on start has no event, and the last tick has `_partialFraction` when it is a partial tick.
- `PeriodicEffect.AskSlot` keeps ticks in order: a tick moves no later than the next tick's scheduled time.

## Code

- `src/FellowshipSim.Core/Engine/PeriodicEffect.cs`: `PeriodicEffect.DamageLogId`, `PeriodicEffect.Target`,
  `PeriodicEffect.LastTickTime`, `PeriodicEffect.TickPredicted`, `PeriodicEffect.Begin`, `PeriodicEffect.BeginSlots`,
  `PeriodicEffect.AskSlot`, `PeriodicEffect.FireSlot`
- `src/FellowshipSim.Core/Engine/Outcomes.cs`: `TickRequest.Fraction`, `IOutcomeSource.TickAt`
