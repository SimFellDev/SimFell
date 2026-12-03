# 0132. The White Witch's Boon: Shield has Winter Rune Shield's damage taken

Status: Accepted

## Context

Effect 2491 "Winter Rune Shield" (GE_DungeonModifier_WinterWitch_BoonAoeBuff_DamageReduction) is applied to its target by
the CRLinkedEffectComponent of effect 2492. Its one modifier is IncomingDamageMultiplier MultiplyCompound 0.5, game data
row DM_WinterWitch.AoeBoon.Buff.IncomingDamageMultiplier.

## Decision

- `EiraTheWhiteWitch.WinterRuneShieldEffectId` is effect 2491.
- `EiraTheWhiteWitch.WinterRuneShieldIncomingDamageMultiplier` (0.5) is effect 2491's IncomingDamageMultiplier, row
  DM_WinterWitch.AoeBoon.Buff.IncomingDamageMultiplier. `EiraTheWhiteWitch.BoonShield` (effect 2492) has it as its
  modifier.

## Code

- `src/FellowshipSim.Core/Dungeons/Affixes/EiraTheWhiteWitch.cs`: `EiraTheWhiteWitch.WinterRuneShieldEffectId`,
  `EiraTheWhiteWitch.WinterRuneShieldIncomingDamageMultiplier`, `EiraTheWhiteWitch.BoonShield`
