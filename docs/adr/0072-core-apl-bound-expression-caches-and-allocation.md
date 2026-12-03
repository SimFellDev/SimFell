# 0072. Bound expressions cache their lookups and loop by index

Status: Accepted

## Context

A bound expression is read at every decision of every fight of a sim, so its lookups and loops are on the hot path. A
`foreach` over a list interface allocates its enumerator.

## Decision

- `BoundAura` searches for the aura of its name again only once its container's auras change (`AuraSearch`), for speed.
- `BoundMemberAura` searches for the aura of its name again only once its container's auras change or the member
  changes (`AuraSearch`), for speed.
- `BoundCooldown` looks its `CooldownState` up again only when the hero's cooldown states change
  (`Hero.CooldownsVersion`). A new fight clears them, and a cooldown's first use adds one.
- `BoundActiveDot` reads `SimulationContext.ActiveEnemies` by index.
- `PropertyExpression.CountMembers` reads the party list with a `for` loop by index.

## Code

- `src/FellowshipSim.Core/APL/Expressions/BoundExpressions.cs`: `BoundAura._search`, `BoundCooldown.State`,
  `BoundActiveDot.Until`, `BoundActiveDot.NumericAt`
- `src/FellowshipSim.Core/APL/Expressions/BoundMemberAura.cs`: `BoundMemberAura._search`
- `src/FellowshipSim.Core/APL/Expressions/Expressions.cs`: `PropertyExpression.CountMembers`
