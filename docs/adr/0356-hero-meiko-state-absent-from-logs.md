# 0356. Meiko's Serenity stacks and combo are engine state the replay never compares

Status: Accepted

## Context

- Auto attacks, Earthwell, Whipping Apex and Warden of the Temple add to Serenity's stacks. In the game the stacks are
  effect 1566 (HealBonusTracker, maxStacks 50), and combat logs never show it.
- Combat logs report no combo.

## Decision

- `Serenity.Stacks` is an internal aura (`AuraDef.Internal`, log ID 0) with `Constants.HealMaxStacks` stacks.
- `Meiko.ComboPoints` is a resource of `HeroMaxResourcesSecond` Combo Builders, and the replay compares none.

## Code

- `src/FellowshipSim.Core/Heroes/Meiko/Abilities/Serenity.cs`: `Serenity.Stacks`
- `src/FellowshipSim.Core/Heroes/Meiko/Meiko.cs`: `Meiko.ComboPoints`
