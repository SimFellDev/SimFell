# 0069. AplProgram binds action lists once and decides without allocation

Status: Accepted

## Context

A sim runs a decision many times per fight. One action list serves every build of a hero, and builds differ in their
abilities (another weapon's ability).

## Decision

- `AplProgram.Bind` binds the lists to one hero: each action has its ability, each list action its list, and each
  expression is a `BoundExpression`. A decision does no string or dictionary work. It casts what
  `AplActionLists.TryAct(Hero, SimulationContext)` on the parsed lists would cast.
- `AplProgram.Bind` leaves out an action naming an ability of another build of the hero. An action naming no ability of
  any build of the hero, or a list action naming no list, throws `InvalidOperationException`.
- `BoundTargetIf.Select` loops by index, because a `foreach` over the `IReadOnlyList` interface allocates its
  enumerator.
- `BoundTargetIf.MemberCrossing` is a method of its own, so `BoundTargetIf.MemberNextChange` allocates the closure only
  for values that cross. A closure's captures are allocated where their scope begins.

## Code

- `src/FellowshipSim.Core/APL/AplProgram.cs`: `AplProgram.Bind`, `BoundTargetIf.Select`, `BoundTargetIf.MemberCrossing`,
  `BoundTargetIf.MemberNextChange`
