# 0080. NextChange is the earliest time a decision's outcome can change with no event

Status: Accepted

## Context

A variable action sets its variable again at each decision. An absorb changes in an event on a hit or a new absorb, and
ends at its end time with no event. Values level until their curves end cannot cross before the curves end.

## Decision

- `AplProgram.NextChange` includes a variable action's condition and value, because a change of the variable's value is
  a change of every expression reading it.
- `BoundTargetIf.NextChange` is the earliest time the pick can change. For `first`, it is a candidate's truth changing.
  For `min` and `max`, it is the end of a candidate's curve, or the first millisecond the pick differs where two
  candidates' values cross.
- `BoundTargetIf.NextChange` skips the crossing search when every candidate's value is level.
- `BoundAbsorb.Until` breaks the value at the first end time of an active absorb.

## Code

- `src/FellowshipSim.Core/APL/AplProgram.cs`: `AplProgram.NextChange`, `BoundTargetIf.NextChange`
- `src/FellowshipSim.Core/APL/Expressions/BoundAbsorb.cs`: `BoundAbsorb.Until`
