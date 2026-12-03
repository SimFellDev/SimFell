# 0358. The Twin Souls abilities model Meiko as the Sibling of Earth

Status: Accepted

## Context

- Twin Souls: Bulwark is ability 1082: "Split your soul into the Sibling of Wind and the Sibling of Earth for up to 20
  seconds. You are in control of the Sibling of Wind. SIBLING OF EARTH: While active, the Sibling of Earth forces all
  enemies within a 1000 radius to attack it." It has a 180 second cooldown.
- The Sibling of Earth's incoming damage is IncomingDamageMultiplier MultiplyCompound of `GE_TauntTotem_Stats`. Combat
  logs (7Zmfx9gq6HjvThzc fight 2) show 0.300 of each hit's unmitigated amount on it.
- The Sibling of Earth's max health is Meiko's max health × (1 + `Constants.TotemHealthTotalSecondaryStatModifier` (2) ×
  (CritChance + Haste + Expertise + Spirit)), the attributes fractions with the crit base in (controller 1083's graph
  172 to 1961, `GE_Shared_InstantMaxHealth_SetByCaller`, row `Meiko.TauntTotem.TotemHealthTotalSecondaryStatModifier`).
  Combat logs (7Zmfx9gq6HjvThzc fight 2): 149,055 against Meiko's 45,307.
- Twin Souls: Army of One is ability 1110: "While Twin Souls: Army of One is active, the Sibling of Earth takes 40%
  reduced damage." Meiko is the controlled Sibling of Earth there. Effect 1547 has IncomingDamageMultiplier × 0.6
  (MultiplyCompound) on her (`GA_Meiko_DurationalMultipleTeleportDamage_New` 242, row
  `Meiko.DurationalMultipleTeleportDamage.IncomingDamageMultiplier`).
- A replay's hits are the log's.

## Decision

- In a sim, `TwinSoulsBulwark.TakeHit` takes each enemy hit on Meiko while the Sibling of Earth lives: the hit's raw
  amount × `Constants.IncomingDamageMultiplier` comes off the Sibling's health, and Meiko's incoming damage factor is 0
  for the hit. The Sibling ends at `Constants.GMMCMeikoTauntTotemDurationC` s or at 0 health.
- `TwinSoulsBulwark.Execute` applies the aura alone in a replay (`Owner.FollowsLog`), so there the Sibling takes nothing
  of Meiko's.
- `TwinSoulsBulwark.SiblingHealthFor` is the game's max health formula above.
- `TwinSoulsArmyOfOne.DamageTaken` (0.6) is a modifier of `TwinSoulsArmyOfOne.Buff` on Meiko herself.

## Code

- `src/FellowshipSim.Core/Heroes/Meiko/Abilities/TwinSoulsBulwark.cs`: `TwinSoulsBulwark.Execute`,
  `TwinSoulsBulwark.TakeHit`, `TwinSoulsBulwark.SiblingHealthFor`
- `src/FellowshipSim.Core/Heroes/Meiko/Abilities/TwinSoulsArmyOfOne.cs`: `TwinSoulsArmyOfOne.DamageTaken`,
  `TwinSoulsArmyOfOne.Buff`
