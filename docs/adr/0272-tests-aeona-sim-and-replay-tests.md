# 0272. Aeona's tests run on PFtrX9RZJxmv1QfT fight 2, measured dungeon fights and her logged Stagger and ticks

Status: Accepted

## Context

- `data/profiles/Aeona` and `Fixtures/aeona_character.json` are the character of PFtrX9RZJxmv1QfT fight 2.
- The catalog has some of the logged augmentations and glyphs alone.
- Aura of Deferred Fate's staggered parts (1002739) and the Stagger ticks (1002696) are a player's source.
- With the damage pattern of generic hits at difficulty 47 and each member's own terms, a fight with no death is no rule
  of the default list: Aeona and Vigour 0.2%, Sylvie 6.2% of 500 fights.
- A Helena member's auras scale the other members' hits (`TankMemberEffect.AllyDamageTaken`).
- A sim makes the party after the fight begins. Every member exists at the fight's first event.
- Aeona's staggered part of her own hit is an `absorbed` event of Aura of Deferred Fate (1002739) with Aeona as source: a
  hook's part after the absorbs, outside the hit's `amount` (driver 0x1450DCF40, listener 0x1452C85F0). With no pool left
  the log's H before Stagger is `amount` less the absorbs' parts plus the part, and the part is 0.3 of H. With Stagger
  alone the log's damage after mitigation is `amount` plus the part. Read as an absorb's part, the part was out of the
  log's T, and the engine's T over it read 1.43 (0.7 of the hit).
- A hit the absorbs take whole has no part: 2,492 of the 2,494 hits with a pool left. The 2 others are 2FWA9pVC1MjLKTzv
  fight 3 at 445.478 s (ability 813, part 4,622, pool left 494) and B8djLF1Gp9qbyzNx fight 23 at 774.630 s (ability 2374,
  part 6,732, pool left 820).
- An Entropy's Claim erosion ticks at its application, then every 1.5 s, and its last tick is in the server frame of its
  end.

## Decision

- `AeonaReplayTests.Aeona_Fights_Replay` writes the imported character's `.simc` profile to the file `AEONA_PROFILE`
  names, without the augmentations and glyphs the catalog lacks. It writes the imported character as JSON to the file
  `AEONA_CHARACTER` names.
- `AeonaSimTests` (WP15's Checks) sims Aeona's default action list against three imported fights of the dungeons with a
  measured enemy run, each with its log's character, party and dungeon, at 500 fights on 4 threads, and a training fight
  with the default damage pattern. `AEONA_SIM=1` runs them, and `AEONA_SIM_DEATHS=0` runs them with no deaths. The rows
  are in `data/research/tank-healer/wp15-aeona/sims.txt`.
- `AeonaSimTests` leaves Aura of Deferred Fate's staggered parts out of MeanHps on both sides. Two rows of their own
  compare them and the Stagger ticks on the members. The members' unmitigated damage taken leaves the Stagger ticks out
  on both sides.
- `AeonaSimTests` prints the share of fights with no death as a comparison.
- `AeonaSimTests` schedules the party's death hooks at `SimTime.Zero`.
- The tank of `AeonaTests` is Xavian, so no tank member's aura scales the other members' hits.
- `AeonaOwnStaggerLogTests` checks Aeona's Stagger of her own hits against the Aeona slices of data/fights by the rules
  above, and does nothing without the fights.
- `AeonaTests.Entropys_Claim_Ticks_At_Application_And_Every_1_5_Seconds` expects ticks at 0, 1.5, 3.0, 4.5 and 6.0 s, the
  last in the frame of the 6 s end. The eruption test and the 8 s erosion case expect each 8 s application to tick at
  application, every 1.5 s, and in the frame of its end.

## Code

- `tests/FellowshipSim.Tests/AeonaReplayTests.cs`: `AeonaReplayTests.Aeona_Fights_Replay`
- `tests/FellowshipSim.Tests/AeonaSimTests.cs`: `AeonaSimTests`
- `tests/FellowshipSim.Tests/AeonaTests.cs`: `AeonaTests`,
  `AeonaTests.Entropys_Claim_Ticks_At_Application_And_Every_1_5_Seconds`
- `tests/FellowshipSim.Tests/AeonaOwnStaggerLogTests.cs`: `AeonaOwnStaggerLogTests`
