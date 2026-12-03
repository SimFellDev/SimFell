# 0316. Tank and healer sims are checked against their logged fights

Status: Accepted

## Context

- WP15's checks of Vigour's default action list use three imported fights of the dungeons with a measured enemy run and a
  training fight with the default damage pattern.
- WP14 measures Xavian's damage taken; the dungeons with a WP16 run are Cithrel's Fall and Empyrean Sands.
  `data/research/tank-healer/wp14-xavian/scripts/logcheck.cs` computes the log's numbers from a fight file.
- A hit's health lost is 0 when an absorb pool is left after the hit (`targetResources.absorb` > 0), and otherwise
  max(amount − absorbed, 0) (`data/research/tank-healer/absorb-driver/answer.md`).
- With the damage pattern of generic hits at difficulty 47 and each member's own terms, a fight with no death is no rule
  of the default action list: 0.2% of 500 fights had no death for Aeona and for Vigour, and 6.2% for Sylvie.
- The party exists only after the fight begins. Every member is in it at the fight's first event.

## Decision

- `VigourSimTests` runs only with `VIGOUR_SIM=1`. Each imported fight is 500 fights at 4 threads with its log's character,
  party and dungeon. The rows are appended to `data/research/tank-healer/wp15-vigour/sims.txt`.
- `VigourSimTests.A_Training_Fight_With_The_Damage_Pattern_Has_Its_Share_Of_Fights_With_No_Death` prints the share of
  fights with no death and asserts no share. Its "Party deaths" event at `SimTime.Zero` subscribes to each member's `Died`.
- `XavianDefensiveSimTests` sims three Xavian fights of Cithrel's Fall and Empyrean Sands: the logged character from
  `combatantinfo`, the default action list, the log's party and the fight's own damage pattern (`PatternReader`), with
  `incoming_damage=true`, 500 fights at 4 threads.
- `XavianDefensiveSimTests.LogNumbers` has each value per second of the fight. L is the sum of health lost over the enemy
  hits on Xavian, O and X the damage his own and other players' absorbs took, and H his own heals' amount on himself.
  `Dtps` is L + X, `Required` L + X − H, `SelfHealingRaw` his heals' amount + overheal on himself, and `OwnAbsorbed` O.
  `XavianDefensiveSimTests.LogOf` computes health lost by the rule above.

## Code

- `tests/FellowshipSim.Tests/VigourSimTests.cs`: `VigourSimTests.An_Imported_Fight_Sims_As_Its_Log`,
  `VigourSimTests.A_Training_Fight_With_The_Damage_Pattern_Has_Its_Share_Of_Fights_With_No_Death`
- `tests/FellowshipSim.Tests/XavianDefensiveSimTests.cs`: `XavianDefensiveSimTests.LogNumbers`,
  `XavianDefensiveSimTests.LogOf`
