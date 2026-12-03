# 0062. Replay-only state comes from the log's proofs

Status: Accepted

## Context

A replay has the log's proc evidence table, the log's health of each enemy and the run's difficulty. One health loss of
an enemy reaches a replay twice: from the hit and from the log's health.

## Decision

- `DefensiveProc` is a proc the log proves (`Hero.AddDefensiveProc`). It fires in a replay alone, at each proof of
  `DefensiveProc.ProcKey` in the replay's proc evidence table, with the proof's enemy, or with the hero's current target
  for a proof without one. `DefensiveProc.Fire` is a hit (Xavian's Solaris, `Hero.DealDefensiveProcHit`) or an effect
  without damage (Helena's Second Wind buff). A proc with `DefensiveProc.SimTriggered` fires from its engine event
  alone, in a sim and in a replay, and a replay leaves the log's proofs for it unread.
- `EnemyTarget.SpiritHealthFraction` is the health fraction `Hero.EarnSpiritPoints` has counted down to. A fraction above
  it gives no Spirit Points until a heal (`EnemyTarget.HealedTo`), so the second report of one loss earns nothing.
- `EnemyTarget.Difficulty` has the run's `DifficultyLevel` only in a replay of a hero with `Hero.ReplayReadsDifficulty`,
  and is null elsewhere.

## Code

- `src/FellowshipSim.Core/Domain/DefensiveProc.cs`: `DefensiveProc`
- `src/FellowshipSim.Core/Domain/Hero.cs`: `Hero.AddDefensiveProc`, `Hero.DealDefensiveProcHit`, `Hero.EarnSpiritPoints`, `Hero.ReplayReadsDifficulty`
- `src/FellowshipSim.Core/Domain/EnemyTarget.cs`: `EnemyTarget.SpiritHealthFraction`, `EnemyTarget.HealedTo`, `EnemyTarget.Difficulty`
