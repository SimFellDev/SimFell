# 0116. The Stag's Instinct comes from the log's events

Status: Accepted

## Context

- The Stag is protective enchant 58: while the defensive ability is active, the hero gains movement speed and damage
  reduction. Its ability 2081 (`GA_Perk_Passive_DamageReductionOrMoveSpeed`) waits for an effect of the hero with its hero
  row's tag (ubergraph offsets 2636 and 3263; Helena's `Warmaster.DefenceBuff.Buff`). It applies the tank buff to a tank
  (`GetHeroRole() == 0`, offsets 150 to 195) and the other buff to any other role (offsets 476 to 926). The other buff ends
  with the trigger effect (offsets 243 and 2250).
- The hero rows' tags are not in the export (Hero To Data Map).
- Effect 2862 The Stag's Instinct, game asset `GE_Perk_DamageReductionOrMoveSpeed_BuffDurational`, is the tank's buff. Its
  IncomingDamageMultiplier MultiplyCompound is row `Perk.DamageReductionOrMoveSpeed.Tank.IncomingDamageReduction`, 0.88. Logs:
  magic hits on Helena under 1002862 have a median engine over log ratio of 1.136 (2,573 hits, 18 fights) and on Meiko 1.137
  (2,241 hits, 16 fights), against 1.000 and 1.082 without it. Its fixed duration is row
  `Perk.DamageReductionOrMoveSpeed.Durational.Duration` (HasDuration), 8 seconds.
- Effect 2863 The Stag's Instinct, game asset `GE_Perk_DamageReductionOrMoveSpeed_Buff`, is the buff of every non-tank role.
  Its IncomingDamageMultiplier MultiplyCompound is row `Perk.DamageReductionOrMoveSpeed.Healer.IncomingDamageReduction`, 0.8.
  Logs: Aeona's hits under 1002863 peak at an engine over log ratio of 1.25 (263 of 964 hits, 8 fights).

## Decision

- `TheStag.TankBuff` (effect `TheStag.TankBuffEffectId` 2862, `TheStag.TankIncomingDamageMultiplier` 0.88,
  `TheStag.TankBuffDuration` 8) and `TheStag.Buff` (effect `TheStag.BuffEffectId` 2863, `TheStag.IncomingDamageMultiplier`
  0.8) are declared auras. A replay takes both from the log's events through the aura sync of the hero's declared auras.
- `TheStag` binds nothing, so a sim applies neither.

## Code

- `src/FellowshipSim.Core/Customization/ProtectiveEnchants/TheStag.cs`: `TheStag.TankBuff`, `TheStag.Buff`
