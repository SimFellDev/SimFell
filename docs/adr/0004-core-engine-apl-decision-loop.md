# 0004. MonteCarloSimulator.RunUntil decides at events, holds and changes the action list reads

Status: Accepted

## Context

- An `interrupt_if` stops a channel. The decision after the stop can cast.
- A `use_off_gcd` action or an auto attack is a candidate under the global cooldown, and a `use_while_casting` action under a cast.
- The reaction delay to a hold is rolled once per hold.

## Decision

- `MonteCarloSimulator.RunUntil` calls `AplProgram.TryInterrupt` before each decision.
- With nothing cast, `RunUntil` decides again at `AplProgram.NextDecision`: the next event, or the time something the
  action list reads changes.
- `RunUntil` lets a `use_off_gcd` or `use_while_casting` action or an auto attack go at the current time after the cast before it, or once it
  becomes ready before the hold ends.
- `MonteCarloSimulator.Decides` runs a decision under a global cooldown or a cast hold only when an action of the lists is a
  candidate under it (`BoundAplAction.IsCandidate`): `AplProgram.HasOffGcdActions` or
  `AplProgram.HasAutoAttacks` for the global cooldown,
  `AplProgram.HasWhileCastingActions` for a cast.
- Under a global cooldown, with every auto attack an unconditional line of the default list and no `use_off_gcd` action,
  `AplProgram.NextDecision` is the next swing. Nothing else in the lists is a candidate before the global cooldown ends.
- `MonteCarloSimulator.NoteHold` records the hold the hero is under as the last to end of a channel, a cast and the global
  cooldown (`SimulationContext.HoldEnds`).

## Code

- `src/FellowshipSim.Core/Engine/MonteCarloSimulator.cs`: `MonteCarloSimulator.RunUntil`, `MonteCarloSimulator.Decides`,
  `MonteCarloSimulator.NoteHold`
- `src/FellowshipSim.Core/APL/AplProgram.cs`: `AplProgram.NextDecision`, `AplProgram.HasAutoAttacks`
