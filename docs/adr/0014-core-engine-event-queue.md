# 0014. SimulationKernel is a reusing binary heap and the one clock of a fight

Status: Accepted

## Context

A fight schedules an event for every cast completion, tick, aura expiry and travelling hit. Allocating an event per
schedule, and building a label string per schedule, costs time in every iteration of a sim.

## Decision

- `SimulationKernel` reuses an event (`Node`) once it has fired or been cancelled (`Free`, `_free`), so a fight allocates
  no event per schedule. Each reuse raises `Node.Generation`. A `ScheduledEvent` holds the generation it saw: a handle on
  an event the queue has since reused is not pending, cancels nothing and keeps the time the event had.
- The queue is a binary heap of `Entry` values. Each entry has its keys (time in milliseconds, then sequence) beside its
  event, and `Entry.Before` compares them as two longs.
- Events at the same timestamp fire in the order they were scheduled, by the sequence.
- `_dequeued` is the event dequeued last. `TryDequeueNode` returns the `Node` itself, and frees it at the next dequeue
  or `Clear`, so its action and hit are readable until then.
- `Node.Label` is the event's name for debugging. Call sites pass a fixed name, such as the ability's, so scheduling
  builds no string.
- `ScheduledEvent.Cancel` takes the event out of the heap at once (`SimulationKernel.Cancel`), so `Count` is the number of
  pending events. A cancelled event left in the heap until its time would keep its action and everything the action holds:
  Fluttercall: Heal schedules the end of a heal past the end of every fight and cancels it at each reassignment, and each
  critical hit on an Amethyst Splinter cancels and schedules its end.
- `PeriodicEffect.Track` drops the fired and cancelled handles of a hasted effect when its list is full, so an effect
  refreshed for a whole fight keeps a few handles.
- `Reschedule` moves a queued event to a new time and action in the order a new event scheduled now would have, updates
  the handle, and returns false for an event fired or cancelled. The sequence only grows, so an unchanged or later time
  moves the event down the heap and an earlier time moves it up.
- `SimulationContext.RunUntil` is the only way simulation time moves forward. It fires every queued event due on the way
  in time order, the hero's aura expiries among them.
- `SimulationContext.Reset` clears the queue, which loses the event of the hero's next aura expiry, so it calls
  `Player.Auras.RunOutIn` to schedule it again.

## Code

- `src/FellowshipSim.Core/Engine/SimulationKernel.cs`: `ScheduledEvent`, `SimulationKernel.Node`,
  `SimulationKernel.Entry`, `SimulationKernel.Count`, `SimulationKernel.TryDequeueNode`, `SimulationKernel.Reschedule`,
  `SimulationKernel.Free`, `SimulationKernel.Cancel`
- `src/FellowshipSim.Core/Engine/PeriodicEffect.cs`: `PeriodicEffect.Track`
- `src/FellowshipSim.Core/Engine/SimulationContext.cs`: `SimulationContext.RunUntil`, `SimulationContext.Reset`
