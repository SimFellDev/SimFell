# 0071. Bound aura reads find an aura by its action-list name, as the action lists see it

Status: Accepted

## Context

Several aura definitions can share a name: copies with another duration or source. A hero with `ITargetEffects` keeps
its own expiry for an effect whose debuff on the enemy has none. The action lists see a proc's gain after the proc
reaction time (`SimulationContext.ProcReactionTime`).

## Decision

- `BoundAura` reads a property of an aura on the hero (buff) or of an effect on the current target (debuff: an aura, or
  an effect the hero keeps, `ITargetEffects`). It finds the aura by its action-list name, as `PropertyExpression` does.
- `BoundAura.Find` returns the aura as the action lists see it (`Aura.Seen`, delayed by the reaction time), and the time
  they see a proc's last gain when that time is after now (`Aura.SeenGainAt`).
- `BoundAura.Until` is the expiry of the aura found now. Another aura of the name appears only in an event, or when the
  action lists see a proc's gain. A `refreshable` read also changes at the first millisecond the aura is in its refresh
  window (`BoundAura.UntilSeen`).
- `BoundMemberAura` reads an aura on the party member `member.*` reads (`member.buff.<aura>.up`, or `.remains`), found as
  `PropertyExpression.MemberAura` finds it. Its remaining time falls a second per second to its expiry. Another aura of
  the name appears only in an event, or when the action lists see a proc's gain on the hero.
- `AuraLookup.On` first asks the hero's `ITargetEffects` and then takes the enemy's aura of that name. An aura has one
  application, so the `pick` argument leaves its result the same.

## Code

- `src/FellowshipSim.Core/APL/Expressions/BoundExpressions.cs`: `BoundAura`, `BoundAura.Find`, `BoundAura.Until`,
  `BoundAura.UntilSeen`
- `src/FellowshipSim.Core/APL/Expressions/BoundMemberAura.cs`: `BoundMemberAura`
- `src/FellowshipSim.Core/APL/Expressions/Expressions.cs`: `AuraLookup.On`, `PropertyExpression.MemberAura`
