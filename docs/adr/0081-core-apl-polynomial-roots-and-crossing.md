# 0081. Polynomial roots by turning points, and crossings by whole milliseconds

Status: Accepted

## Context

`BoundExpression.NextChange` needs the first time a curve's numerator or denominator passes 0. The polynomials are of
low degree, and the simulation time is in whole milliseconds. Rounding moves a computed change by a millisecond or two.

## Decision

- `Polynomial` arrays have their coefficients from x⁰ up.
- `Polynomial.Roots` adds the real roots of a polynomial between `low` and `high` to a list. Between two turning points
  a polynomial rises or falls, so each stretch between them has at most one root. The turning points are the roots of
  the derivative, found by the same method.
- Every root of a polynomial is within Cauchy's bound. `Polynomial.Roots` narrows the search range to 1 + the largest
  ratio of a coefficient to the leading coefficient.
- `Polynomial.Halve` finds the root between `a` and `b` by halving the stretch, and requires `p(a)` and `p(b)` to have
  opposite signs.
- `Crossing.First` returns the first whole millisecond after the current time and before `until` at which the
  expression's truth differs from its truth now. The truth changes only at a root of one of the polynomials, in the
  milliseconds after now. With no such millisecond it returns `until`, the end of the curve.
- `Crossing.FirstAround` searches the milliseconds within two of a root, in the milliseconds after now, because rounding
  moves a change by a millisecond or two. It returns the first millisecond after now and before `limit` at which the
  change holds, or null.

## Code

- `src/FellowshipSim.Core/APL/Expressions/BoundExpressions.cs`: `Polynomial`, `Polynomial.Roots`, `Polynomial.Halve`,
  `Crossing.First`, `Crossing.FirstAround`
