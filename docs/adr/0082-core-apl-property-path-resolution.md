# 0082. Property paths resolve in one order, with SimulationCraft's names

Status: Accepted

## Context

Action lists follow SimulationCraft's grammar. SimulationCraft calls a damage over time effect a dot, says `ticking` for
a dot that is up, and makes an aura refreshable in its pandemic window, the last 30% of its duration. The engine keeps
cooldowns under the ability's own name ("Cold Snap"), and the action lists name an ability by its action-list name. A
hero's build is fixed once the hero is built.

## Decision

- `PropertyExpression` reads a path in these forms: a `Named` value; a resource (`winter_orbs` or
  `resource.winter_orbs`) or its room left (`spirit.deficit`); `<scope>.<name>.<property>` with a scope in `Scopes`;
  `<scope>.<name>` with a scope in `BuildScopes` (1 when the build has it); `active_dot.<name>` (the enemies in combat
  with that debuff); `variable.<name>`; a `Numbered` path (`incoming_damage_5s`); a party member's `member.<value>`
  (`MemberValues`) or `member.buff.<aura>.<property>`.
- `PropertyExpression.DotScope` (`dot`) is SimulationCraft's name for a damage over time effect and is the same as
  `DebuffScope`.
- The `ticking` aura property is SimulationCraft's word for a damage over time effect that is up, with the same value as
  `up`.
- `PropertyExpression.RefreshableFraction` is 0.3, SimulationCraft's pandemic window: an aura is refreshable in the last
  30% of its duration.
- `PropertyExpression.Property` is null for a build part or a variable. A property its scope lacks reads as `up`, or as
  `ready` for a cooldown.
- `PropertyExpression.MemberAuraProperties` has `up` and `remains` alone. Any other property on
  `member.buff.<aura>` reads as `up`.
- `BoundExpression.BindProperty` resolves a property in the order of `PropertyExpression.EvaluateNumeric`: a named value,
  then a resource, then a scoped path, else 0.
- `BoundCooldown` and `PropertyExpression.EvaluateNumeric` look a cooldown up by the ability's own name (`Ability.Name`,
  "Cold Snap"), with the action-list name only for a hero with no such ability.
- `PropertyExpression.BuildScopes` (`talent`, `blessing`, `legendary`, `weapon_trait`, `weapon`) read the hero's build: 1
  when the hero has a talent, blessing, legendary or weapon trait of that name, or a weapon or weapon ability with a name
  starting with it. `BoundExpression.BindProperty` binds a build scope to a `BoundConstant`, because the build stays the
  same through a fight.
- `GroupExpression` keeps a parenthesized expression's parentheses, and `AplFormatter` writes them back from it.

## Code

- `src/FellowshipSim.Core/APL/Expressions/Expressions.cs`: `PropertyExpression`, `PropertyExpression.DotScope`,
  `PropertyExpression.RefreshableFraction`, `PropertyExpression.Property`, `PropertyExpression.EvaluateNumeric`,
  `GroupExpression`
- `src/FellowshipSim.Core/APL/Expressions/PropertyExpression.Names.cs`: `PropertyExpression.AuraProperties`,
  `PropertyExpression.MemberAuraProperties`, `PropertyExpression.BuildScopes`
- `src/FellowshipSim.Core/APL/Expressions/BoundExpressions.cs`: `BoundExpression.BindProperty`, `BoundCooldown.For`
