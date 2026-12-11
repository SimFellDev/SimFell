# 0184. Raw fight fields keep the combat log's own meanings and numbers

Status: Accepted

## Context

- A DungeonStart event's `level` is the run's difficulty.
- A Heal event's `overheal` is its overheal. A shield buff's `absorb` is the damage the shield takes up.
- A unit's `absorb` is the sum of the unit's absorbs' amounts after the event.
- The combat log re-encodes the game's `EHitType`. The game's ordinals differ: Miss 1, Parry 2, Dodge 7, Block 8.
  Counts of enemy-to-player damage in the 56 whole-fight files: Hit 132,275; Critical 1,316; Miss 5,099; Block 18,997;
  Dodge 10,879; Parry 21,804.
- Miss is amount 0 on enemy melee Attacks on a tank: 5,099 hits, 1,582 of Helena's 32,092 melee Attacks (4.9%).
- Dodge (7) is amount 0. In 20 Helena fights 7 is on 1,486 of 32,092 melee Attacks (4.6%) against 0.05 dodge. In 16
  Meiko fights 7 is on 6,463 of 24,161 (26.7%) against dodge 0.20 (base 0.05, Spirited Vortex +0.15; Meiko's parry is
  0.10), with 8 on 8.7%.
- Immune (10) is a hit with no health lost and no absorb's part (hit flags 0x20, 0x14508F939, build 27271866). Its 573
  events in 10 fights of patch 5.2.0 have an `amount` of 0. The hits on a Xavian under Decree of the Sun (effect 2557)
  and on a player under Ancestral Intervention (effect 2712) have it: JwTgytkjcd3YmxWH fight 19 at 32,352,839, and
  6MzG2Ffjq1Hb7ZcL fight 6 at 4,151,381, the time of 2712's `applybuff`. Xavian's parries under Decree of the Sun keep 8.
- A raw fight's top-level values other than its events are small.

## Decision

- `RawEvent.Level` has a DungeonStart event's level, the run's difficulty, and `RawEvent.GameMode` its `gameMode`.
- `RawEvent.Overheal` has a Heal event's overheal, and `RawEvent.Absorb` a shield buff's absorb.
- `RawUnitResources.Absorb` has the log's absorb.
- `RawHitType` numbers are the combat log's own: `Miss` 0, `Hit` 1, `Critical` 2, `Block` 4, `Dodge` 7, `Parry` 8,
  `Immune` 10.
- `RawFightHead` keeps each head value as its own `JsonDocument` and leaves the documents undisposed.

## Code

- `src/FellowshipSim.Engine/Replay/RawEvent.cs`: `RawEvent.Level`, `RawEvent.Overheal`, `RawEvent.Absorb`
- `src/FellowshipSim.Engine/Replay/RawUnitResources.cs`: `RawUnitResources.Absorb`
- `src/FellowshipSim.Engine/Replay/RawHitType.cs`: `RawHitType`
- `src/FellowshipSim.Engine/Replay/RawFightHead.cs`: `RawFightHead`
