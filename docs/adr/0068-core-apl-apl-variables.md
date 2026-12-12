# 0068. An action-list variable belongs to one bound program and one fight

Status: Accepted

## Context

A `variable` action sets a value in a decision. Only a bound `AplProgram` runs variable actions, and one bound program
runs many fights, each with its own `SimulationContext`.

## Decision

- `PropertyExpression.EvaluateNumeric` reads an action-list variable as 0.
- The two-argument `BoundExpression.Bind` has no variable table, so a variable bound by it reads 0.
- `BoundVariableSlot` belongs to the fight it was set in. In a new fight (another `SimulationContext`) it reads
  `BoundVariableSlot.Default` until a `variable` action sets it.
- `BoundVariable` changes only when a `variable` action sets it in a decision, so it is a `BoundEventValue`.

## Code

- `src/FellowshipSim.Core/APL/Expressions/Expressions.cs`: `PropertyExpression.EvaluateNumeric`
- `src/FellowshipSim.Core/APL/Expressions/BoundVariables.cs`: `BoundVariables`
- `src/FellowshipSim.Core/APL/Expressions/BoundExpressions.cs`: `BoundExpression.Bind`, `BoundVariableSlot`, `BoundVariable`
