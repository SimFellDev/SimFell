# 0073. A bound expression solves its next change as a quotient of polynomials in time

Status: Accepted

## Context

An action list's condition is read at every decision. `BoundExpression.Bind` resolves every name of an
`IAplExpression` to the ability, resource state, cooldown or aura it reads, so an evaluation does no string or
dictionary work. A bound expression gives the same values as the `IAplExpression` it was bound from.

Between events each value is a quotient of two polynomials in time. Resources, enemies and health change only in
events. An aura read changes when the aura runs out, and a cooldown read changes when a charge returns. A remaining time
falls a second per second. Sums, products and quotients of these values are again quotients of two polynomials.

## Decision

- `TimeCurve` is a value as a function of the milliseconds τ after the current time: `Numerator`(τ) / `Denominator`(τ),
  each a polynomial with its coefficients from τ⁰ up.
- `BoundExpression.Until` is the next break of `EvaluateNumeric` with no event before it: the next time an aura it reads
  runs out, a charge returns or a remainder wraps. It is `SimTime.Infinite` when only an event changes the value.
- `BoundExpression.Curve` is `EvaluateNumeric` from now to `Until`, as a `TimeCurve` in the milliseconds after now.
- `BoundExpression.IsLevel` is true when `EvaluateNumeric` keeps its value until `Until`. The curve is then constant,
  and `NextChange` builds no curve and solves no crossing.
- `BoundExpression.NumericAt` is `EvaluateNumeric` at a time between the current time and `Until`, with no event before
  that time.
- `BoundExpression.NextChange` is the earliest time after the current time at which `Evaluate` can give another value
  with no event before it, or `SimTime.Infinite`. A value read as a truth changes where its numerator or its denominator
  is 0.
- `BoundBinary` reads a quotient or a remainder by a divisor of exactly 0 as 0. A divisor with a moving curve leaves 0
  the next millisecond, so `BoundBinary.Until` ends there.
- A remainder wraps where the quotient passes a whole number and where the divisor passes 0. `BoundBinary.Until` solves
  both.
- A comparison changes where the difference of its sides passes 0 (or the equality tolerance of 0.0001), where the
  difference has a pole, and where a side's curve ends. `BoundBinary.NextChange` solves the numerator less and plus
  0.0001 for `==` and `!=`, the numerator for the other comparisons, and the denominator for all of them.
- `BoundFunction` breaks where an argument's curve ends, and where its value jumps or takes another curve: `floor`,
  `ceil` and `round` where the argument passes a whole number (a half for `round`), `abs` where the argument passes 0,
  and `min` and `max` where the argument they read passes another argument.
- `BoundFunction.Until` searches its crossings from a millisecond before now. A boundary the argument is on now is
  left in the next millisecond.
- The value of a step function (`floor`, `ceil`, `round`) jumps. Its change is the first millisecond around a crossing
  with another value, from `Crossing.FirstAround`.

## Code

- `src/FellowshipSim.Core/APL/Expressions/BoundExpressions.cs`: `BoundExpression`, `BoundExpression.Until`,
  `BoundExpression.Curve`, `BoundExpression.IsLevel`, `BoundExpression.NumericAt`, `BoundExpression.NextChange`,
  `TimeCurve`, `BoundBinary.Arithmetic`, `BoundBinary.Until`, `BoundBinary.Curve`, `BoundBinary.NextChange`
- `src/FellowshipSim.Core/APL/Expressions/BoundFunction.cs`: `BoundFunction`, `BoundFunction.Until`
