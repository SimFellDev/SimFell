# 0048. Creature ability hits and effects on the party

Status: Accepted

## Context

A creature ability's damage or healing effect has a calculation preset and a coefficient of a creature attribute. Some
effects have more coefficients under other tuning keys: a soaked and an unsoaked hit (`UnsoakedStrengthCoefficient`), a
burst and a periodic part. Game data names a school with an element after it (`Magic / Water`, `Physical / Bleed`). The
game's damage-taken formula takes a school's flag pair only for an effect with that school (binary 0x145107A70, build
26320967). A `CRUserDefinedHealCalculation` heals a share of the target's maximum health. Game data modifier op
`Multiplicitive` and `MultiplyCompound` name the two multiplier ops. Combat logs give a hit taken as unmitigated, mitigated
(block included), absorbed and amount.

## Decision

- `CreatureAbilityEffect` is an effect an ability applies that is not a hit (stun, slow, debuff, buff), by game data effect
  `Id`. `Duration`, `Period` and `MaxStacks` are null where the record has none.
- `CreatureAbilityHit` is a damage or healing effect, game data `EffectId` with a calculation preset. Its raw amount is
  `Coefficient` x the creature's `Attribute`, before the difficulty's damage scale. A periodic hit (`Period`) ticks for
  `Duration` seconds.
- `CreatureAbilityHit.Variants` holds the effect's other coefficients (`CreatureCoefficientVariant`: tuning key and value);
  it is empty for an effect with one.
- `CreatureAbilityHit.School` is the school the damage-taken formula reduces the hit by, null where the effect and its
  ability name none. `Element` is the part after the school's name.
- `CreatureAbilityHit.Spread` is null where the preset's `EffectCalculationPreset.DefaultSpread` applies.
- `CreatureAbilityHit.TargetFlags` is the preset's flags with the four flags of the Physical and Magic pairs cleared for a
  hit with no `School`.
- `CreatureAttribute.UserDefined` is a `CRUserDefinedHealCalculation`.
- `CreatureEffectAuras.AuraOf` maps op `Multiplicitive` to `ModifierOp.MultiplyAdditive`, `MultiplyCompound` to
  `ModifierOp.MultiplyCompound`, and any other op to `ModifierOp.Additive`. Modifiers are per stack, only those of a
  `StatType` attribute count, and an effect with none has a null aura.
- `DamageSchool` is an effect's asset tag `EffectType.Physical` or `EffectType.Magic`, and picks the school term of
  `SimulationContext.DealDamageTo`.
- `DamageTaken` is in the combat log's terms: `Unmitigated` = `Amount` + `Mitigated` + `Absorbed`, and `Mitigated` includes
  `Blocked`. A miss, dodge or parry is 0 in each field. `Unmitigated` is the raw amount times the enemy's crit multiplier on
  a crit. `Mitigated` is what the member's terms took off, block and `StatType.DamageMitigationScale` among them.

## Code

- `src/FellowshipSim.Core/Domain/CreatureAbilityEffect.cs`: `CreatureAbilityEffect`
- `src/FellowshipSim.Core/Domain/CreatureAbilityHit.cs`: `CreatureAbilityHit`, `Variants`, `School`, `Element`, `Spread`,
  `TargetFlags`
- `src/FellowshipSim.Core/Domain/CreatureCoefficientVariant.cs`: `CreatureCoefficientVariant`
- `src/FellowshipSim.Core/Domain/CreatureAttribute.cs`: `CreatureAttribute.UserDefined`
- `src/FellowshipSim.Core/Domain/CreatureEffectAuras.cs`: `CreatureEffectAuras.AuraOf`
- `src/FellowshipSim.Core/Domain/DamageSchool.cs`: `DamageSchool`
- `src/FellowshipSim.Core/Domain/DamageTaken.cs`: `DamageTaken`
