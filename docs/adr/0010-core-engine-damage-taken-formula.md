# 0010. A party member's damage taken follows the game's native formula and its game values

Status: Accepted

## Context

Native function `0x145107A70` computes a party member's damage taken. After the outcome it multiplies the terms in
this order: armor, Avoidance, `StatType.IncomingDamageMultiplier`, the school, `StatType.AoeIncomingDamageMultiplier`,
then block. A blocked hit is `max(..., 1)` in the same function.

Armor's damage reduction is Blueprint `HeroItemStatCalculation.CalcDamageReductionFromArmorValue`:

- Offset 166 is `Multiply_DoubleDouble(ArmorValue, 0.00052)`, the numerator scalar.
- Offset 249 is `Multiply_DoubleDouble(Abs(ArmorValue), 0.00048)`, the denominator scalar.
- Offset 0 reads curve row `Global.ArmorToDamageReductionMultiplier`, 0.7, the denominator constant.
- `ArmorValue` is an `IntProperty`.

Block:

- Armor's share of a block's flat reduction is curve row `Global.Block.ArmorToFlatDamageReductionScalar`, 0.15, through
  `GEC_BlockDamageReductionFlat`.
- `StatType.BlockDamageReductionMultiplier` is the attribute's base 1.0 (`CRBasicAttributeSet` constructor, binary
  0x1450BB9F2) times the `Multiplicitive` modifier of `GE_HeroAttributesBase`, `GEC_BlockDamageReductionMultiplier`, curve
  row `Global.Block.IncomingDamageMultiplier` 0.8. The block term reads it at native 0x145107C1D.

Miss: a preset with `EffectCalculationFlags.Miss` has the literal 0.05 at binary 0x148D2A9CC (driver 0x1450DD077). A
preset without the flag has 0 (0x1450E312D). Combat logs agree: 115 misses of 2,210 auto attack hits on Meiko in
2NwV9b6jdhFnzXJk fight 2 (5.2%), and 56 of 1,082 on Helena in 1p7AXmHfwV9CYMxR fight 30 (5.2%).

`StatType.DamageMitigationScale`: the `CRAttributeSet` constructor stores 1.0 to its base and current value (binary
0x1450BBBB3, 0x1450BBBBD).

Absorbs:

- `DefaultGame.ini` `[/Script/fellowship.CRCharacterBase]` has `DefaultAbsorbDeductionCritScaler=0.5`. The field is a
  Config field at `CRCharacterBase` +0xCF8, reflection record 0x148B4B2F0. The ini value replaces the C++ default 1.0 at
  0x1452E1FC9. In the absorb loop, 0x1450D90F0 returns the factor at 0x1450D937E, and 0x1450E4E5E multiplies the absorb's
  consumption scaler by it when the caster's absorb crit roll succeeds.
- The absorb crit roll's chance is 2c / (1 + c) of the caster's live CritChance c (0x1450D9308). The roll is once per
  absorb and hit (binary 0x1450D9351 to 0x1450D9369), cached per absorb by 0x1450D4AF0. An absorb with no hero caster has
  no roll.

## Decision

- `DamageTakenFormula` holds the game values, and `SimulationContext.DealDamageTo` applies the terms in the order of
  native function `0x145107A70`.
- `DamageTakenFormula.ArmorScalar` is 0.00052, `ArmorAbsScalar` is 0.00048 and `ArmorToDamageReductionMultiplier` is 0.7.
- `DamageTakenFormula.ArmorMultiplier` truncates Armor to a whole number before use, because the Blueprint's `ArmorValue`
  is an `IntProperty`. The multiplier is 1 − 0.00052·A / (0.7 + 0.00048·|A|).
- `DamageTakenFormula.BlockArmorToFlatDamageReductionScalar` is 0.15, `BlockDamageReductionMultiplier` is 0.8 and
  `BlockMinimumDamage` is 1.0.
- `DamageTakenFormula.MissChance` is 0.05 for a preset with `EffectCalculationFlags.Miss`, and 0 without it.
- `DamageTakenFormula.DamageMitigationScale` is 1.0.
- `DamageTakenFormula.AbsorbDeductionCritScaler` is 0.5, and `DamageTakenFormula.AbsorbCritChance` is 2c / (1 + c).
- `DamageTakenFormula.TankShareFlags` are the flags a hit on a member with `PartyMember.TankShares` keeps: the incoming
  damage multipliers and both schools' pairs. The hero's auras on that member therefore act on the share.

## Code

- `src/FellowshipSim.Core/Engine/DamageTakenFormula.cs`: `DamageTakenFormula.ArmorScalar`, `ArmorAbsScalar`,
  `ArmorToDamageReductionMultiplier`, `BlockArmorToFlatDamageReductionScalar`, `BlockDamageReductionMultiplier`,
  `MissChance`, `DamageMitigationScale`, `BlockMinimumDamage`, `AbsorbDeductionCritScaler`, `AbsorbCritChance`,
  `ArmorMultiplier`, `TankShareFlags`
- `src/FellowshipSim.Core/Engine/SimulationContext.cs`: `SimulationContext.DealDamageTo`
