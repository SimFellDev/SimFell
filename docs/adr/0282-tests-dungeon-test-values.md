# 0282. Dungeon and affix tests assert game data values, logged health and JSON round trips

Status: Accepted

## Context

- Game data, build 26320967: dungeon affix 24 (Anomalous Orbs) has ability 1949, creature 286 and the creature's
  abilities 1903 (Detonate) and 1902. Dungeon affix 25 (Storm Shield) has ability 1946 and effect 2699 (Storm's Fury).
  The generated classes `DungeonAffixes.AnomalousOrbs.g.cs`, `DungeonAffixes.StormShield.g.cs` and
  `AnomalousOrbGameCreature.g.cs` hold their values.
- A stack of Anomalous Residue on a gem at the overcap's 1,500 gem power raises Stamina by 1 + 0.00005 x 480 = 1.024, and
  the Stamina part of max health with it. Combat logs, 1cAfr4DvZKzMqV76 fight 10: Xavian's max health steps by 1.0224 at
  Residue: Sapphire or Residue: Emerald with both colours at 1,500 (41,446 at the start).
- Anomalous Orbs have six Residue colours. Twelve orbs dying together give each colour more than three stacks, and the
  colour's cap (`AnomalousResidueMaxStacks`) alone holds each at three.
- The engine reports a cast as it completes. A cast begun before a pull ends completes up to one cast time later.
- Deathless Katrine's logged health at Eternal 27 is 6,581,643: the game data health 29,075.305 times the Eternal 27 health
  scale 226.36.
- Al'zerac's Shackle's Freeze lasts 3 s (weapon power 348) and its Slow 15 s.
- A web worker sends each `MonteCarloChunk` through JSON. A sim's settings, the dungeon's values among them, go through
  JSON with the rest of the `DungeonProfile`.
- A fight's times are whole milliseconds.
- Ice Shardling is the name of creatures 152 and 161.

## Decision

- `DungeonAffixTests.The_Affix_Values_Are_The_Game_Data` checks the Anomalous Orbs and Storm Shield values as numbers:
  spawn time 128 to 148 s, 3 orbs, up to 3 s between orbs, Detonate cast time 15, initial cooldown 0, interrupt cooldown
  12, CC cooldown 9, Anomalous Instability incoming damage multiplier 4, Residue 480 gem power a stack for at most 3 stacks
  and 60 s, orb base health 3727.757, Storm Shield spawn period 59 to 72 s, countdown 8 s, Storm's Fury crit chance 0.2 for
  20 s.
- `DungeonAffixTests.Residue_Over_The_Gem_Power_Cap_Raises_Max_Health_Through_Stamina` expects the Stamina part of max
  health times 1 + 0.00005 x the overcap power a Residue stack adds.
- `DungeonAffixTests.An_Orbs_Death_Gives_A_Stack_Of_Residue_Of_Its_Colour_Up_To_Three_For_Sixty_Seconds` kills twelve
  orbs at 10 s and expects each colour at 1 to `AnomalousResidueMaxStacks` stacks.
- `DungeonTests.CastTime` (2.5 s) is the time past a pull's end within which a cast completes.
- `DungeonTests.An_Enemy_Has_Its_Hit_Points_Times_The_Difficulty_Health_Scale` gives Deathless Katrine 29,075.305 hit
  points at Eternal 27 and expects 6,581,643 max health.
- `DungeonTests.An_Enemy_Keeps_Its_Shackle_Slow_Ticks_After_Its_Pull_Duration` ends the pull
  `AlzeracsShackle.FreezeLandSeconds` + 3 + 3 s after the cast: 3 s into the Slow, 12 s before it runs out.
- `DungeonTests` sends each chunk of `MonteCarloSimulator.RunChunk` through JSON before `MonteCarloSimulator.Combine`, and
  expects the combined result to equal the direct run.
- `DungeonTests` sends a `DungeonProfile` through JSON with `JsonSerializerOptions.Web` and expects the same `Format`
  output and `Groups`.
- The length-variance assertions in `DungeonTests` compare times with a tolerance of 0.001 s.
- `EnemySettingsTests` expects a group named Ice Shardling with no `CreatureId` to have a null `Creature`.

## Code

- `tests/FellowshipSim.Tests/DungeonAffixTests.cs`: `DungeonAffixTests.The_Affix_Values_Are_The_Game_Data`,
  `DungeonAffixTests.Residue_Over_The_Gem_Power_Cap_Raises_Max_Health_Through_Stamina`,
  `DungeonAffixTests.An_Orbs_Death_Gives_A_Stack_Of_Residue_Of_Its_Colour_Up_To_Three_For_Sixty_Seconds`
- `tests/FellowshipSim.Tests/DungeonTests.cs`: `DungeonTests.CastTime`,
  `DungeonTests.An_Enemy_Has_Its_Hit_Points_Times_The_Difficulty_Health_Scale`,
  `DungeonTests.An_Enemy_Keeps_Its_Shackle_Slow_Ticks_After_Its_Pull_Duration`
- `tests/FellowshipSim.Tests/EnemySettingsTests.cs`: `EnemySettingsTests`
