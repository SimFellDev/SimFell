# 0019. A hasted periodic effect ticks on hasted time, with a fixed duration and a server-frame end

Status: Accepted

## Context

- The game runs on server frames. A partial final tick shorter than one frame never happens. Combat logs: Bursting Ice
  @ 29.587 in yMAZVJL9hTpFjqbC fight 7 ends shortly after its last full pulse, with no partial pulse.
- Bursting Ice pulses re-time when Inspired Allegiance ends mid-debuff (combat logs).
- The game setting for the shortest partial tick of a Dot or Hot effect is 0.1 seconds.

## Decision

- `PeriodicEffect.ServerFrameSeconds` is 1/30 and is the default `minPartialSeconds` of `PeriodicEffect.Begin`.
- `PeriodicEffect.MinHastedPartialTickSeconds` is 0.1. When a Dot or Hot effect's duration runs out, its partial final
  tick is skipped when the elapsed time is under this value; equal runs. The elapsed time is the time its period timer
  has run, the time since the last tick was due at the hasted rate. The tick's factor is elapsed / rate.
- `PeriodicEffect.BeginHasted` ticks after `basePeriodSeconds` of the hero's hasted time, so ticks speed up or slow down
  the moment haste changes. The duration is fixed, and the partial final tick is the hasted progress left.
- With a damage log ID, a tick moved by `IOutcomeSource.TickAt` fires at the time given. Its `HastedTimer` runs from the
  previous tick to its own fire time, raising `PeriodicEffect.TickPredicted` and firing no tick.
- `damageOverTime` applies to an effect of `EffectType.Dot` or `EffectType.Hot` with a damage log ID. Its ticks run on
  the game's period timer (`HastedTimer.StartPeriod`), and a haste change inside a tick repeats the tick a server frame
  later. The period timer moves a tick to the time `IOutcomeSource.TickAt` gives, and the next period runs from there.
  A timer from the last tick predicts a moved tick. A repeated tick is predicted a server frame after the last.
- With `retimeOnHasteChange` false, a tick's period is fixed by the haste at the moment the previous tick fired.
- The duration runs out at the nominal end: no more ticks fire, and the partial tick is measured there.
- A tick due at the same moment as the duration running out is a full tick, not the partial one. `DurationRunsOut` is
  queued after it, so the duration runs out with no progress left. A duration of a whole number of periods ends on a
  tick.
- A damage over time's partial tick reads how long its period has run (period minus remaining) when the duration runs
  out, so a re-arm since the last tick shortens it.
- The partial tick and the end are `AuraContainer.ExpiryLagSeconds` (1/60 s) after the duration runs out, the frame
  delay of any timed aura.
- `PeriodicEffect.ChangePeriod` sets a new unhasted period for a running `BeginHasted` effect. The time left to the next
  tick keeps its fraction of the period.
- `PeriodicEffect.Refresh` restarts the duration of a `BeginHasted` effect to run out `durationSeconds` from now. The
  period timer runs on, so the next tick comes when it was due. It returns false and changes nothing for an effect that
  ended, an effect whose duration already ran out (its last tick under way), and an effect from `Begin`.

## Code

- `src/FellowshipSim.Core/Engine/PeriodicEffect.cs`: `PeriodicEffect.ServerFrameSeconds`,
  `PeriodicEffect.MinHastedPartialTickSeconds`, `PeriodicEffect.BeginHasted`, `PeriodicEffect.ChangePeriod`,
  `PeriodicEffect.Refresh`, `PeriodicEffect.PeriodTimer`
- `src/FellowshipSim.Core/Domain/Aura.cs`: `AuraContainer.ExpiryLagSeconds`
