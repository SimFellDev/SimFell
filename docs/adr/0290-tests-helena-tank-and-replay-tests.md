# 0290. Helena's replay and tank tests measure her fights in data/fights against the log's rates

Status: Accepted

## Context

- A log whose player has no combatant info has no build to replay (7Q1wTztGbqpCm9ga fight 8).
- The log's health loss of a hit on the player is max(amount - absorbed, 0): health settles at the health before less that,
  and the absorb restores min(absorbed, amount). In a slice file with `amountIsHealth`, the loss is the hit's amount.
- WP20's rule: an avoided hit has no `unmitigatedAmount`, and counts at its ability's mean landed unmitigated amount.
- In the Helena slices of data/fights a hit's event has her Toughness (resource type 3) in `targetResources`, and her event
  before it has the reading before. Where the two readings are of different tiers, the hit's reduction is the higher
  tier's. With the hit taking the higher reading (`LogHitTaken.ResourceShare`), the exact replay's damage after mitigation
  over the log's is 1.000 at the median, over 463 hits whose reading at the hit is the higher and 1,457 whose reading before
  it is. 21,490 hits have one tier. With the tier from the Toughness of her latest cast less her hits since, hits of a tier
  below the log's read 1.10 to 1.33 (data/research/tank-healer/tank-residue/Helena-mit-before.txt).

## Decision

- `HelenaReplayTests.Helena_Fights_Replay` replays every downloaded fight in data/fights for its Helena players and does
  nothing with none downloaded. It skips a player whose script has no character.
  - `HELENA_FIGHT` (a report code, or "code_fight") limits it to one fight.
  - `HELENA_CHARACTER_JSON` writes the replayed character to that path.
  - `HELENA_HITS_CSV` writes every hit pair.
  - `HELENA_FREEDICE` (a number of runs) adds a free dice replay of each fight.
- `HelenaTankFights.HitsByTier` counts the landed hits of the last sims by Helena's Toughness tier at the hit. The caller
  clears it.
- `HelenaTankFights.Rates` holds a tank's rates a second and casts a minute by ability ID:
  - `Dtps` is L + X: L the log's health loss, X the part other players' absorbs took.
  - `NetDamage` is L + X - H, H the amount of the hero's own heals.
  - `RawSelfHealing` is the own heals' amount plus overheal.
  - `OwnAbsorbed` is O, the part the hero's own absorbs took.
  - In a sim X is 0, `Dtps` is `MeanDtps` and `NetDamage` is the external healing required.
- `HelenaTankFights.Log` computes L by the rule above.
- `HelenaTankFights.LogUnmitigatedDtps` sums each enemy hit's `unmitigatedAmount` on the player, with WP20's rule for an
  avoided hit.
- `HelenaTankFightTests` sims three imported Helena fights of dungeons with a merged WP16 run (Cithrel's Fall, Empyrean
  Sands), each with the log's party, against the log's rates. `HELENA_TANK_REPORT` names a label, and the test writes the
  rates to data/research/tank-healer/wp14-helena/<label>.txt. Without the fight files it does nothing.
- `HelenaTankFightTests.A_Training_Fight_Casts_The_Defensive_Abilities_And_Needs_Less_External_Healing` runs 300 s training
  fights of the Helena of Prvc4XmbdHBaVRKy fight 12 (its `combatantinfo` build), 500 fights at 4 threads, against the
  default damage pattern. The default list casts Shields Up, Hold the Line, Iron Wall and Grand Melee, and its external
  healing required is lower than that of the same fights with `HelenaTankFightTests.DefensiveLines` removed.
- `HelenaToughnessTierLogTests` checks the Toughness tier rule above.

## Code

- `tests/FellowshipSim.Tests/HelenaReplayTests.cs`: `HelenaReplayTests.Helena_Fights_Replay`
- `tests/FellowshipSim.Tests/HelenaTankFights.cs`: `HelenaTankFights.HitsByTier`, `HelenaTankFights.Rates`,
  `HelenaTankFights.Log`, `HelenaTankFights.LogUnmitigatedDtps`
- `tests/FellowshipSim.Tests/HelenaTankFightTests.cs`: `HelenaTankFightTests.Fights`, `HelenaTankFightTests.DefensiveLines`,
  `HelenaTankFightTests.A_Training_Fight_Casts_The_Defensive_Abilities_And_Needs_Less_External_Healing`
- `tests/FellowshipSim.Tests/HelenaToughnessTierLogTests.cs`: `HelenaToughnessTierLogTests`
