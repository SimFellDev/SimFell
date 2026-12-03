# 0020. HastedTimer re-arms a period timer on a Haste change as the game does

Status: Accepted

## Context

- A timer's progress runs at (1 + haste) per second. A haste change part way through rescales the time left from that
  moment. Combat logs show it: Amethyst Splinter ticks speed up as soon as Spirit of Heroism starts.
- The game binds the Haste attribute's change to a handler. The handler re-arms every running Dot or Hot effect the
  character applied at Period / Haste(now), with a first delay of new period x remaining / old period.
- A Haste change inside the tick's own execution reads a remaining of 0. A first delay of 0 fires on the next server frame:
  the tick comes again one server frame later, and later ticks come every new period from it.
- The game runs an effect's damage execution in the period callback. A tick's own hits are part of the tick's execution.
- An ability activation runs before the frame's timers (`SimulationContext.AbilityActivation`). A Haste change there reads
  the time left against the previous frame's time. The re-armed timer stays pending until this frame's timer update adds
  the frame's time, so the next tick comes one server frame later (`PeriodicEffect.ServerFrameSeconds`). A second change in
  the same activation reads the pending timer's own time left.
- Rescheduling runs on every haste change.

## Decision

- `HastedTimer.StartPeriod` is the period timer of an EffectType.Dot or EffectType.Hot effect, re-armed by these rules.
- `HastedTimer.Update` inside a tick's execution (`_executing`) records the change in `_rearmedInTick` and leaves the time
  left alone. The timer re-arms from the tick once the tick's execution ends.
- `HastedTimer.Update` during an ability activation adds one server frame of hasted progress to the time left, once per
  activation. `_shiftedActivation` holds the activation that last moved the timer, so a second change in that activation
  adds no further frame.
- `HastedTimer.Rearm` sets a first delay of 0 at the tick: a repeated tick on the next server frame, then every new period
  from the tick. With `keepMove`, the repeated tick keeps the time an outcome source gave the next tick
  (`IOutcomeSource.TickAt`).
- `HastedTimer.DamageLogId` names the tick's own hits. A hit an outcome source lands later still lands inside the tick.
- `HastedTimer.RunInLastTick` runs an action as part of the last tick's execution, for what the game runs inside the tick.
  A haste change in the action re-arms the period timer from that tick.
- The constructor builds the `_due` and `_repeat` delegates once per timer.

## Code

- `src/FellowshipSim.Core/Engine/HastedTimer.cs`: `HastedTimer.StartPeriod`, `HastedTimer.Update`, `HastedTimer.Rearm`,
  `HastedTimer.RunInLastTick`, `HastedTimer.DamageLogId`, `HastedTimer._due`, `HastedTimer._repeat`,
  `HastedTimer._shiftedActivation`
- `src/FellowshipSim.Core/Engine/SimulationContext.cs`: `SimulationContext.AbilityActivation`
