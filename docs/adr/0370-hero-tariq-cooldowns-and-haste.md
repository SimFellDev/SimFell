# 0370. Tariq's cooldowns and haste

Status: Accepted

## Context

- Game data cooldowns: Face Breaker 6s, Culling Strike 6s, Chain Lightning 8s, Leap Smash 20s, Heavy Strike 8s, Skull
  Crusher 1s, Thunder Call 45s and Focused Wrath 90s. Haste scales the first six. Cooldown reduction and recovery alone
  scale Thunder Call and Focused Wrath.
- Wild Swing has no cooldown effect in the game data. Hammer Storm has no cooldown in the game data.
- Haste on a single-charge cooldown is a reduction at the cast: the cooldown is base / (1 + haste), and it then runs in
  real time at recovery rate 1. Haste on a charge cooldown is an acceleration.
- Ace of Spades: "Your Chain Lightning now has charges".

## Decision

- `FaceBreaker`, `CullingStrike`, `ChainLightning` and `LeapSmash` call `SetCooldown(AbilityCooldown, scalesWithHaste:
  true)`. `HeavyStrike` calls `SetCooldown(HeavyStrike.CooldownSeconds, scalesWithHaste: true)` with
  `CooldownSeconds` 8.0, and `SkullCrusher` calls it with `SkullCrusher.CooldownSeconds` 1.0.
- `ThunderCall` and `FocusedWrath` call `SetCooldown(AbilityCooldown)` with no haste scaling.
- `WildSwing` calls `SetCooldown(AbilityGlobalCooldown, scalesWithHaste: true)` and sets `IgnoresCooldownRecovery` and
  `IgnoresCooldownReduction`:
  its cooldown is its global cooldown, divided by (1 + haste) as the cast commits, outside Cooldown Recovery and Cooldown
  Reduction. Wild Swing
  and Skull Crusher are ready when their global cooldown ends, at any haste.
- `HammerStorm` calls no `SetCooldown`.
- `ChainLightning.SetCharges` (Ace of Spades) calls `SetCooldown(AbilityCooldown, charges, scalesWithHaste: true)`:
  the charges recharge with haste as an acceleration, as native charges do.

## Code

- `src/FellowshipSim.Core/Heroes/Tariq/Abilities/FaceBreaker.cs`: `FaceBreaker` constructor
- `src/FellowshipSim.Core/Heroes/Tariq/Abilities/CullingStrike.cs`: `CullingStrike` constructor
- `src/FellowshipSim.Core/Heroes/Tariq/Abilities/ChainLightning.cs`: `ChainLightning` constructor, `ChainLightning.SetCharges`
- `src/FellowshipSim.Core/Heroes/Tariq/Abilities/LeapSmash.cs`: `LeapSmash` constructor
- `src/FellowshipSim.Core/Heroes/Tariq/Abilities/HeavyStrike.cs`: `HeavyStrike.CooldownSeconds`
- `src/FellowshipSim.Core/Heroes/Tariq/Abilities/SkullCrusher.cs`: `SkullCrusher.CooldownSeconds`
- `src/FellowshipSim.Core/Heroes/Tariq/Abilities/ThunderCall.cs`: `ThunderCall` constructor
- `src/FellowshipSim.Core/Heroes/Tariq/Abilities/FocusedWrath.cs`: `FocusedWrath` constructor
- `src/FellowshipSim.Core/Heroes/Tariq/Abilities/WildSwing.cs`: `WildSwing` constructor
- `src/FellowshipSim.Core/Heroes/Tariq/Abilities/HammerStorm.cs`: `HammerStorm`
- `tests/FellowshipSim.Tests/Functional/Tariq/TariqCooldowns.cs`: `TariqCooldowns`
