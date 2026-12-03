# 0300. Functional tests force random outcomes through decorators of the outcome source

Status: Accepted

## Context

The engine rolls no dice itself. Every random outcome (procs, crits, travel times, damage spread, targets, rolled durations) is a call
on `SimulationContext.Outcomes`. A sim sets it to `RandomOutcomeSource`, and a replay sets it to the combat log's answers. The engine
decides a hit's random parts once, at release: `IOutcomeSource.ResolveHit` returns a `HitOutcome` (crit, travel time, spread), and
`IOutcomeSource.Land` multiplies the damage by `HitOutcome.Spread`. A cast's hits can land after `Cast` returns: a falling comet, a
channel's ticks.

## Decision

- A test wraps the current outcome source in a decorator and changes one fight's outcomes with no engine code change.
  `OutcomeSourceDecorator` forwards every call to `Inner`, and a subclass overrides only the call it controls.
- Decorators stack with the last installed outermost: `NoDamageSpread(ForcedCrits(ForcedProcs(RandomOutcomeSource)))`. Tests install
  them through `StepForcing` alone, and each installation holds from that moment to the end of the fight. A test therefore calls it
  before the action it affects. Each decorator controls a different call, so the order of installation is free. Forced crits share one
  `ForcedCrits` per fight, created on first use.
- `ForcedCrits` stores a cast's crit override by ability name. `SetNext` arms it, the hero's `OnCastStarted` for that ability activates
  it, and it holds until that ability's next cast. It calls the wrapped `ResolveHit` first, so the dice roll as usual, then sets
  `HitOutcome.IsCrit` on hits that can crit. Missed hits, hits that cannot crit and engine-forced crits (`HitRequest.ForcedCrit`) keep the
  wrapped result.
- `ForcedDurations.RollDuration` calls the wrapped source's `RollDuration` on every call, also when `force` supplies the seconds, so the
  random sequence stays the same.
- `NoDamageSpread` calls the wrapped `ResolveHit` and sets `Spread` to 1.0 on its result. The +/-10% spread is gone, and damage compares
  as exact ratios. The wrapped source still rolls the spread, so the random sequence and the seed's other outcomes stay the same.
- `StepForcing.WithoutDamageSpread` removes the +/-10% spread for the rest of the fight, unlike the game and the sims, so a damage test
  checks exact values. Crits still roll, and a test of exact damage pins crit to 0 or forces it.
- A proc `ForcedProcs` forces skips the wrapped source's roll and shifts the random sequence for every later outcome. Tests force every
  outcome they read, so the shift leaves them unchanged. `ForcedProcs.Rolls` records every `RollProc` call with its chance, forced or
  not, and a test reads a proc's chance through `ForcedProcs.ChancesOf` in place of many rolls.
- A test of a proc chain forces the proc on for its first N rolls and off after, because a chain whose proc always
  triggers never ends (`RimeTalents.Cascading_Blitz_And_Bursting_Swallows_Chain_Until_A_Swallow_Does_Not_Trigger`: N
  Bursting Swallows triggers give N pulses, N Anima and 3 + N swallow hits from a Cold Snap).

## Code

- `tests/FellowshipSim.Tests/Functional/Harness/OutcomeSourceDecorator.cs`: `OutcomeSourceDecorator`
- `tests/FellowshipSim.Tests/Functional/Harness/ForcedCrits.cs`: `ForcedCrits.SetNext`, `ForcedCrits.ResolveHit`
- `tests/FellowshipSim.Tests/Functional/Harness/ForcedDurations.cs`: `ForcedDurations.RollDuration`
- `tests/FellowshipSim.Tests/Functional/Harness/ForcedProcs.cs`: `ForcedProcs.Rolls`, `ForcedProcs.ChancesOf`
- `tests/FellowshipSim.Tests/Functional/Harness/NoDamageSpread.cs`: `NoDamageSpread.ResolveHit`
- `tests/FellowshipSim.Tests/Functional/Harness/StepForcing.cs`: `StepForcing.ForceProcs`, `StepForcing.ForceDurations`, `StepForcing.WithoutDamageSpread`, `StepForcing.Cast`
- `tests/FellowshipSim.Tests/Functional/Rime/RimeTalents.cs`:
  `RimeTalents.Cascading_Blitz_And_Bursting_Swallows_Chain_Until_A_Swallow_Does_Not_Trigger`
