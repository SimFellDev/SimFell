# 0130. Storm Shield's aura has the damage taken of effect 2698

Status: Accepted

## Context

Dungeon affix 25 has the text: "Periodically, players will charge up with red lightning for 8 seconds, after which a
massive bolt strikes all players [...] Players who survive the massive bolt are granted Storm's Fury for 20 seconds,
granting +20% critical strike chance."

Game data:

- Blueprint GA_DungeonModifier_StormShield (ability 1946) calls WaitForModifierTrigger at ubergraph 4410, with no pause.
- GA_DungeonModifier_StormShield applies effect 2698 with Storm Shield (effect 2700) to every player (ubergraph 762 and
  904), with no link condition, and removes it after the bolt (3645). The bolt reads it too.
- Effect 2698 is GE_DungeonModifier_StormShield_ShieldBuff_DR. Its one modifier is IncomingDamageMultiplier
  MultiplyCompound, row StormShield.ShieldBuff.IncomingDamageMultiplier.
- Storm's Fury is effect 2699, applied at ubergraph offset 5217.

Logs:

- The first Storm's Fury comes 67.1 s to 78.7 s into the run. Each follows the previous at least 59.1 s later (median
  67 s), out of combat and in boss fights (Ab1yCxVcNBHPz6t8 fight 7: 20 bolts, 7 in boss fights; CwmX2Tb8GA6hyc1v
  fight 8: 18 bolts, 5).
- The bolt comes 8.01 s after the charge (median, in each of the 9 downloaded fights with the affix).
- The logs have 2700 alone (1002700). Every enemy hit on a player under it has twice the engine's damage after mitigation
  without the term, physical and magical (Helena's 18 fights: 2,386 hits, Storm Shield: Lightning Strike, Attack, Bite,
  Peck; Meiko's 16 fights: 1,205 hits).

## Decision

- The charge comes through `ModifierTimer` with `paused` off: every `SpawnPeriodMin` to `SpawnPeriodMax` seconds,
  uniform, from the run's start and again from each charge. A charge due in a boss fight waits for the boss's window.
- `StormShield.Shield` is Storm Shield (effect 2700) on the hero through the charge, with effect 2698's
  `Constants.ShieldBuffIncomingDamageMultiplier`.
- The bolt comes `Constants.CountdownTimer` s after the charge. `StormShield.StormsFury` is Storm's Fury (effect 2699) on
  the hero after the bolt: `StormsFuryCritChance` for `StormsFuryDuration` s, one stack, refreshed by a new one.

## Code

- `src/FellowshipSim.Core/Dungeons/Affixes/StormShield.cs`: `StormShield.Begin`, `StormShield.Shield`,
  `StormShield.StormsFury`
