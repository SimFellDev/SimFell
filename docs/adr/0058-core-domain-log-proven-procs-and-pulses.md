# 0058. Defensive procs and logged pulses fire at the log's proofs in a replay

Status: Accepted

## Context

Some procs and pulses have a trigger or timing the engine has no model of. The log proves each one by its proc evidence
or its hits.

## Decision

- `Hero.AddDefensiveProc` declares a proc the log proves, listed in `Hero.DefensiveProcs`. It fires in a replay only.
  `fire` runs at each proof of `procKey` in the log: its proc evidence entry, of any kind a proc roll reads. It runs with
  the proof's enemy, or the current target for a proof without one. `fire` deals the proc's damage (Xavian's Solaris,
  through `DealDefensiveProcHit`) or does the proc's other work (Helena's Second Wind buff).
- With `simTriggered` true, the hero's code fires the proc from an engine event (a hit taken, a block). A replay fires it
  from that event too and never at the log's proofs.
- `Hero.DealDefensiveProcHit` deals one hit of a defensive proc at the log's amount (`IOutcomeSource.LoggedHitAmount`),
  in an exact replay and in free dice.
- `Hero.AddLoggedPulse` declares a pulse with timing from the log (Xavian's Aura of Solace). A replay calls `pulse` at
  each group of its log hits, the hit evidence of `procKey`, as for `AddDefensiveProc`.
- `Hero.PulsesFollowLog` is true in a replay, exact or free dice, where every logged pulse fires at its log hits. In a
  sim it is false, and the hero code's own periodic chain deals the pulses.

## Code

- `src/FellowshipSim.Core/Domain/Hero.cs`: `Hero.AddDefensiveProc`, `Hero.DefensiveProcs`, `Hero.DealDefensiveProcHit`,
  `Hero.AddLoggedPulse`, `Hero.PulsesFollowLog`
