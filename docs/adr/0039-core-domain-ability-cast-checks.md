# 0039. Ability cast checks, global cooldown and held presses

Status: Accepted

## Context

An action list checks every ability on every decision and discards the reason a cast is refused. The APL vocabulary finds
each ability's override of `CanCast(SimulationContext)` by reflection, and the browser app's build trims non-public methods
nobody calls directly. The decision loop needs the time at which a refused ability can become castable with no event in
between. Some abilities start a global cooldown of their own: game data gives it as the ability's own global cooldown
effect (Tariq's Skull Crusher). Vigour's Grand Design reads "Hold down the ability button until a cast bar is displayed".
A replay begins a held press with a `begincast` in the log.

## Decision

- `Ability` has `[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicMethods)]`. Trimming keeps its
  non-public methods for `APL.AplVocabulary`, and `AplVocabulary` finds the overrides of `CanCast(SimulationContext)`.
- `Ability.CanCast(SimulationContext, bool explain, out CastRefusal refusal)` gives a refusal's `CastRefusalKind`, and
  builds its `Reason` text only when `explain` is true. The default checks charges and cooldown (`Cooldown`). An
  ability with a resource cost or another requirement overrides it with its own checks (`Requirement`).
- `Ability.NextCastChange` is the earliest time after now at which `CanCast` can change with no event before it: the return
  of a charge while none is left. The resources and auras the checks read change in events.
- `Ability.UsableDuringGcd` allows a cast while the global cooldown runs. The cast still waits for a cast or channel to end
  and starts its own global cooldown. `IgnoresGcd` skips both.
- `Hero.GlobalCooldownSeconds` is 1.5 seconds before haste, a value the user gave. With
  `Hero.GlobalCooldownScalesWithHaste` (true by default; false for Mara) haste shortens it.
- `Ability.GlobalCooldownSeconds` is the global cooldown the ability starts, before haste, when it differs from the hero's
  (game data: the ability's own global cooldown effect, Tariq's Skull Crusher). Null means the hero's.
- `Ability.Held` marks the button held down for its next press. A replay holds a press the log begins with a `begincast`.
- `CastBonus.SimContext` is the cast's fight, for effects that keep state between casts and forget it in a new fight.

## Code

- `src/FellowshipSim.Core/Domain/Ability.cs`: `Ability` (attribute), `Ability.CanCast`, `Ability.NextCastChange`,
  `Ability.UsableDuringGcd`, `Ability.GlobalCooldownSeconds`, `Ability.Held`
- `src/FellowshipSim.Core/Domain/Hero.cs`: `Hero.GlobalCooldownSeconds`, `Hero.GlobalCooldownScalesWithHaste`
- `src/FellowshipSim.Core/Domain/CastBonus.cs`: `CastBonus.SimContext`
- `src/FellowshipSim.Core/Engine/CastRefusal.cs`, `CastRefusalKind.cs`
