# 0151. A replay gives the hero the class tuning value of the fight's date

Status: Accepted

## Context

Rime's `BalancingDamageAura` (class damage tuning) rose on 2026-08-27, per the user. Logs from before that date run below
the current value.

## Decision

`ClassTuningHistory.Apply` gives a hero the class tuning value in force on the fight's date, so a replay of a log from
before a change compares like for like with the engine's current value. `ClassTuningHistory.All` has Rime's change on
2026-08-27 with 1.0 before it.

## Code

- `src/FellowshipSim.Engine/Replay/ClassTuningHistory.cs`: `ClassTuningHistory.All`, `ClassTuningHistory.Apply`
