# 0126. Anomalous Orbs follow the game's spawn rule and the party's measured stops

Status: Accepted

## Context

Dungeon affix 24 has the text: "Three Anomalous Orbs spawn near enemies periodically. [...] the orbs cast Detonate, an
interruptable cast [...] Anomalous Orbs take 400% increased damage while not actively casting Detonate. [...] Each
Anomalous Orb players destroy grants +480 Gem Power to the corresponding color of the Orb that was destroyed".

Game data and the binary:

- An orb is creature 286 (`AnomalousOrbGameCreature`), with 0 Spirit Points.
- Blueprint GA_DungeonModifier_Passive_AnomalousOrbs (ability 1949) calls WaitForModifierTrigger at ubergraph 1373. It
  resumes the timer on combat begin at 6924 and pauses it on combat end at 6997. The pause at 1638 comes before the first
  wait starts (binary 0x145121B5A).
- Each orb of a spawn comes after its own 0 to `OrbRandomMaxDelayBetweenIndividualOrbSpawn` seconds (offset 3447).
- Out of a boss fight a spawn needs an enemy in combat that is neither a boss nor an affix enemy, and is skipped without
  one (offsets 1847, 2879, 3076). The next wait is a new draw.
- An orb casts Detonate from entering combat: creature 286's `DetonateInitialCooldown`, and AIBC_Base sets
  AIPhase.DefaultCombat at its first threat.
- A completed cast kills the orb (K2_OnEndAbility, Auth_KillCharacter at offset 1300). The kill's health event has the
  orb as its source (binary 0x1452E5387), and GrantBuffOnDeath needs another source (offsets 254-301), so that death
  gives no Residue.
- The 2 s of Global.AbilityPadding.Interrupt and Global.AbilityPadding.CC run beside the recast, not after it (binary
  0x145148840, a cooldown effect of its own).
- Anomalous Instability is effect 2711, with IgnoreTags CharacterStatus.Internal.Casting.
- An orb's death gives a stack of Anomalous Residue of the orb's gem colour, drawn uniformly from the six (offset 6110;
  ability 1902 GrantBuffOnDeath). The six Residue auras are game effects 2704 to 2708 and 2710.
- Covetous Greed (effect 3271) multiplies gem power MultiplyCompound, after the Additive sum.

Logs:

- The first Detonate begincast follows the orb's first event by 0.10 s (median, 120 orbs, the 6 downloaded fights with
  the affix).
- Recasts after a party stop come 9.02 s later (Ab1yCxVcNBHPz6t8 fight 7, 22 recasts; AFan1VtPvjYW3y7K fight 4, 6), and
  12.02 s after an interrupt (7w6mAjpTVgD14aHQ fight 11, VP9bnawhd6prjfKN fight 6).
- The median orb life is 13.2 s in VP9bnawhd6prjfKN fight 6 (24 orbs) and 13.0 s in 8vb2pTAhFQRcktaD fight 2 (24 orbs).
- The party stops an orb's first Detonate a median 2.14 s after it begins in Ab1yCxVcNBHPz6t8 fight 7 (27 casts) and
  2.17 s in 7w6mAjpTVgD14aHQ fight 11 (9 casts).
- The party stops a later Detonate a median 2.21 s after it begins in 8vb2pTAhFQRcktaD fight 2 (19 casts) and 2.07 s in
  AFan1VtPvjYW3y7K fight 4 (6 casts).
- 26 of the 27 orb deaths in Ab1yCxVcNBHPz6t8 fight 7 and all 24 in CwmX2Tb8GA6hyc1v fight 8 give Gunde a Residue stack
  within 0.1 s, each lasting 60.0 s (median).

## Decision

- An enemy named `AnomalousOrbs.OrbName` (creature 286's name) is an orb and a priority target. Each enemy line of the
  dungeon's text with that name is an orb. A text with no such line spawns orbs through `ModifierTimer` with `paused`
  on: a spawn every `SpawnTimeMin` to `SpawnTimeMax` seconds, uniform, the first from the run's start and each later one
  of combat, of `NumOfOrbs` orbs.
- `AnomalousOrbs.SpawnWave` follows the game's rule. Out of a boss fight a wave needs an enemy in combat that is neither a
  boss nor an affix enemy. Each orb comes after its own random delay.
- `AnomalousOrbs.RuleOrbSeconds` (13.0) is the seconds a rule orb is in combat. It is party behaviour, from the median
  orb lives above.
- `AnomalousOrbs.PartyFirstStopSeconds` (2.15) is the seconds from an orb's first Detonate to the party's stop, and
  `AnomalousOrbs.PartyRecastStopSeconds` (2.15) the seconds from a later Detonate to the party's stop. Both are party
  behaviour, from the medians above. The orb recasts `DetonateCcCooldown` after a party stop and
  `DetonateInterruptCooldown` after an interrupt of the hero's.
- A completed Detonate kills the orb and gives no Residue (`Orb.Detonated`).
- `AnomalousOrbs.Instability` is Anomalous Instability (effect 2711), on an orb while it is not casting:
  `AnomalousInstabilityIncomingDamageMultiplier` times the damage. A hit of an effect whose calculation preset has
  ApplyTargetIncomingDamageHealingMultipliers off takes none of it (`Hero.DamageMultiplierAgainst`).
- `AnomalousOrbs.Residue` has the Anomalous Residue aura of each gem colour on the hero (effects 2704 to 2708 and 2710):
  `AnomalousResidueAdditionalGemPowerPerStack` power a stack, at most `AnomalousResidueMaxStacks`, for
  `AnomalousResidueDuration` s from the last stack.
- `AnomalousOrbs.SetResidue` sets the hero's gem power of a colour to its bound power plus the Residue stacks' power. The
  hero's gem power multipliers scale both, because they multiply after the Additive sum (Covetous Greed, effect 3271,
  MultiplyCompound). A colour with no power gets its gem with its first stack.

## Code

- `src/FellowshipSim.Core/Dungeons/Affixes/AnomalousOrbs.cs`: `AnomalousOrbs.Begin`, `AnomalousOrbs.SpawnWave`,
  `AnomalousOrbs.RuleOrbSeconds`, `AnomalousOrbs.PartyFirstStopSeconds`, `AnomalousOrbs.PartyRecastStopSeconds`,
  `AnomalousOrbs.Instability`, `AnomalousOrbs.Residue`, `AnomalousOrbs.SetResidue`, `AnomalousOrbs.Orb`
