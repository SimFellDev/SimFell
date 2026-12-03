# 0056. Tank and healer health comes from the log, and the tank passive comes from the role

Status: Accepted

## Context

- The Stamina formula lacks terms for tank and healer builds. The Sin Warding set bonus (effect 2274, MaxHealth x 1.05
  at 2 pieces) and Heart of Stone (effect 89, StaminaToMaxHealthMultiplier x 1.025 to 1.093) are in no record of the
  Codex export. In D1fBhVPkwYKXWbpr fight 1, Helena has 40,896 health against the formula's 35,408.
- The tanks' passive is `GE_Shared_Tank_ReducedIncomingDamage`, effect 2445, infinite. It multiplies
  PhysicalIncomingDamageMultiplier and MagicalIncomingDamageMultiplier by 0.90 (MultiplyCompound, row
  `Shared.Tank.ReducedIncomingDamage`). It is a PassiveGameplayEffect of `BP_Hero_Meiko` (defaults.json line 116),
  `BP_Hero_Warmaster` (Helena, line 105) and `BP_Hero_Sune` (Xavian, line 107), the three heroes with role `Role.Tank`.
  The export's hero records name no passive effect. A hero record's own IncomingDamageMultiplier is 1 for every hero.
- No log event shows the tank passive.

## Decision

- `Hero.Record` is the hero's game data record (role, main stat, base health, avoidance and threat attributes), from the
  generated half's `HeroRecord`. The `Hero` constructor reads it once into `StatBlock.BaseHealth` and
  `StatBlock.StaminaToMaxHealth`, so an override returns a value set before the constructor runs.
- `Hero.TakesLoggedHealth` is true for a tank or a healer. Such a hero takes its build's max health
  (`CharacterBuild.MaxHealth`, a log's combatantinfo `health`) at import, and a replay takes the log's max health and
  health. A DPS hero has upstream's formula health in a sim and in a replay.
- `TankReducedIncomingDamage.Has` selects the passive by `Role.Tank`. `TankReducedIncomingDamage.Multiplier` is 0.9, and
  the term counts once because the record's IncomingDamageMultiplier is 1.
- `TankReducedIncomingDamage.Aura` is an engine-internal aura (`AuraDef.Internal`).

## Code

- `src/FellowshipSim.Core/Domain/Hero.cs`: `Hero.Record`, `Hero.TakesLoggedHealth`, `Hero.ResetCombatState`
- `src/FellowshipSim.Core/Domain/TankReducedIncomingDamage.cs`: `TankReducedIncomingDamage.Multiplier`,
  `TankReducedIncomingDamage.Aura`, `TankReducedIncomingDamage.Has`
