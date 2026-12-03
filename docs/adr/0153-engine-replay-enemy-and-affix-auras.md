# 0153. PartyBuffs models affix and creature auras with their game data modifiers and log evidence

Status: Accepted

## Context

Dungeon affixes and creatures put auras on players and on enemies. Each entry below gives the aura's source, its effect
modifier and the log evidence for it.

- Greedy: Greedspawned affix. Effect modifier `DamageScale`, Multiplicitive per stack, 1.02, at most 10 stacks.
- Storm's Fury: Storm Shield affix 25, ability 1946 (Storm Shield: Lightning Strike). Effect modifier `CritChance`,
  Additive. In the logs the Environment gives it to every player of a Storm Shield run (16 downloaded fights).
- Storm Shield: Storm Shield affix 25, ability 1946. Damage taken x 0.5 for the 8 s countdown. In the logs the
  Environment gives effect log ID 1002700 to every player of a Storm Shield run.
- The White Witch's Boon: Shield: Eira the White Witch affix 22, effect 2492. Damage taken x 0.5 of its linked effect
  2491. In the logs a Winter Rune gives 1002492 to the player who steps in.
- Runic Aegis: Xurath, Fist of the Warden, effect 3033. No modifier of its own.
- Shadow Lord's Weakness: Emissary of the Shadow Lord, effect 2219. No modifier of its own.
- Rain of Blood: Overlord Varux. Damage dealt per stack, effect modifier `DamageScale`, Multiplicitive, 1.05, at most 100
  stacks.
- Returned Buff: Deathless Katrine's Sever Soul (ability 589), effect 2463, modifier `DamageScale` MultiplyCompound 1.4.
  In the logs Rime's hits under it exceed the engine's hits without it (NhBnFXmy3bJg9Cav fight 33).
- Piercing Strike: Cruel Warden, ability 915. Effect 2209, Armor Multiplicitive 0.8 for 6 s on the player it hits, from
  the creature's generated record. In the logs the tanks' hits under 1002209 read 0.89 to 0.94 of the engine's hits
  without it (Helena, Meiko and Xavian, `data/research/tank-healer/tank-armor-terms/*-gleaming2.txt` and `*-oak.txt`).
- Crush Armor: Barbarous Lasher, ability 609. Effect 730, Armor Multiplicitive 0.9 a stack, 99 stacks, 12 s, from the
  creature's generated record. The codex's 99-stack value -8.9 is 1 + 99 x (0.9 - 1). Tanks' hits under 1000730 read
  0.941 and 0.946 of the engine's without it and 1.000 with it (Helena 8vb2pTAhFQRcktaD fight 2, Xavian
  CwmX2Tb8GA6hyc1v fight 8), and 0.965 and 1.018 in Xavian's 3ZFzwxmn4JaYqR12 fight 1. Helena's pWmcV42K39GHTLQX fight 23
  (no Oak, 299 hits) reads 1.000 without it and 1.053 with it. That reading has no explanation.
- Ferocious Bite: Dire Wolf, ability 2090. Effect 2882 `GE_SP_FrostWolf_Bite_Debuff`, `PhysicalIncomingDamageMultiplier`
  Multiplicitive 1.05 a stack, 3 stacks, 6 s (generated record, row
  `SP_FrostWolf.Bite.Debuff.IncomingPhysicalDamageMultiplier`). The log has no 1002882. Each Bite applies one stack of
  the bleed 2881 and one of 2882 (`GA_SP_FrostWolf_Bite` ubergraph 156 and 231), both AggregateByTarget with row
  `SP_FrostWolf.Bite.Debuff.StackCountMax`. Tanks' hits under 1002881 read 0.91 to 0.94 of the engine's without it
  (Helena Prvc4XmbdHBaVRKy fight 12, xkGbdm8aNDwTcgjF fight 17; Meiko Hzc78X3TFPvMVnhb fight 3, PFtrX9RZJxmv1QfT fight 2).
- Anomalous Instability: Anomalous Orb affix. Increased damage taken. In the logs hits on targets with it exceed the
  engine's (Fc8v6yWxD14GQMnV fight 19, pWmcV42K39GHTLQX fight 23).
- Vulnerable: Godfall Wardstone, applied when stunned or interrupted through Brittle (ability 898) and through Focusing
  (ability 896). Effect modifier `IncomingDamageMultiplier`, Multiplicitive, 4.0. In the logs Rime's hits on Godfall
  Wardstones exceed the engine's without it (GWChJ8P7tn6fHgV3 fight 20, AY1m6jPKTZyx4vz2 fight 9).
- Greed's Embrace: Greedspawned Demon. Reduced damage taken, `IncomingDamageMultiplier` 0.2. In the logs hits fall below
  the engine's, and the log's mitigated part of a hit is this 0.8 (pWmcV42K39GHTLQX fight 23 at 41061874: amount 1,022,
  mitigated 4,087).
- Blood Scent: Stalking Grim. Effect modifier `IncomingDamageMultiplier`, increased per stack, 1.1, at most 100 stacks.
  In the logs hits exceed the engine's more with more stacks (dBgbn8wD1RxL7Kma fight 9).

## Decision

- `PartyBuffs.All` has an entry for each aura above with its modifier. An enemy aura's entry has its damage taken alone.
- Storm Shield's and The White Witch's entries are `StormShield.StormsFury`, `StormShield.Shield` and
  `EiraTheWhiteWitch.BoonShield`.
- Runic Aegis and Shadow Lord's Weakness are auras with no modifier. `HealthReplay` multiplies Unholy Hymn's hits by
  `RunicAegis.FactorOn` while the log's aura is up, and the Shadow Lord's Aura's pulses by
  `ShadowLordsWeakness.FactorOn` at the log's stacks.
- Piercing Strike, Crush Armor and Ferocious Bite take their modifiers from the creature's generated record through
  `PartyBuffs.EnemyDebuff`. Ferocious Bite's debuff has the log ID of the bleed 2881 and follows the logged 1002881's
  stacks.
- The replay script drops Greed's Embrace from the comparison.

## Code

- `src/FellowshipSim.Engine/Replay/PartyBuffs.cs`: `PartyBuffs.All`, `PartyBuffs.EnemyDebuff`,
  `PartyBuffs.GreedyEffectId`, `PartyBuffs.RainOfBloodEffectId`, `PartyBuffs.ReturnedBuffEffectId`,
  `PartyBuffs.PiercingStrikeEffectId`, `PartyBuffs.CrushArmorEffectId`, `PartyBuffs.FerociousBiteBleedEffectId`,
  `PartyBuffs.FerociousBiteDebuffEffectId`, `PartyBuffs.WardstoneVulnerableEffectId`,
  `PartyBuffs.WardstoneFocusingVulnerableEffectId`, `PartyBuffs.GreedsEmbraceEffectId`, `PartyBuffs.BloodScentEffectId`
