# 0164. A logged hit on the player takes its school and preset from its creature hit

Status: Accepted

## Context

- FellowshipLogs ability type 1024 (`master_data.abilities[].type` "1024") is Magic. Measured on the 56 whole-fight
  files, enemies' landed hits on DPS and healer players with no absorb, block or avoided hit of the ability in the file:
  the share of the hit to health over the player's armor multiplier is 0.75 to 1.05 on 1,126 of 1,653 hits of type 1
  (the armor's term) and 0.95 to 1.55 on 1,086 of 1,757 hits of type 1024 (no armor term),
  data/research/tank-healer/wp10/schools2.txt.
- Thorns (Wild Bloom) is passive ability 2212 of parent `GA_Shared_ReflectDamage`. Its hit is effect 2846
  `GE_Shared_ReflectDamage_Damage`, Physical whatever the school of the hit it reflects, with preset
  `EffectCalculationPresets.EnemyPhysicalDirect` (export effect 2846 `calculationPreset`). The generated creature records
  have no hit of a passive ability.
- Arcane Volley (ability 749) logs its direct hits (effect 909, `EnemyMagicalArea`) under 749 and its DoT ticks (effect
  908, `EnemyMagicalOT`) under 1000908.
- Exsanguinating Strike (ability 2111) logs effect 2911 under 2111 and Final Blow (effect 2909, `FlatTrue`) under 1002909
  (the 1002909 rows of the Meiko, Vigour, Sylvie and Aeona measures).
- Judgement's `FlatTrue` effect 2945 is the boss's damage to itself (export role `SelfRemainingHealthDammage`).

## Decision

- `IncomingHitTerms.MagicAbilityType` is 1024.
- `IncomingHitTerms.ThornsAbilityId` is the constant 2212.
- `IncomingHitTerms.CreatureHitOf` picks, for a logged ability ID (a slot's ability or a `SubAbilities` entry), the slot's
  first damaging hit that logs under no ID of its own: not a DoT (`Period` and `Duration` set), not a preset with no
  target flag (`FlatTrue`), and not an effect whose log ID is in `loggedIds`. Where every hit is one of these, it picks the
  slot's first damaging hit.
- A hit whose effect has the ID as its log ID is that hit.
- The result is null where no creature has one, or where the creatures' hits of the ID differ in school or preset.

## Code

- `src/FellowshipSim.Engine/Replay/IncomingHitTerms.cs`: `IncomingHitTerms.MagicAbilityType`,
  `IncomingHitTerms.ThornsAbilityId`, `IncomingHitTerms.CreatureHitOf`
