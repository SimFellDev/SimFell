# 0322. Vigour tests hold the log evidence of their values

Status: Accepted

## Context

- Lightshaper's Ward (1001342, ×0.8), Ceremony of Light (1002278, ×0.9) and Residual Luminosity (1002838, ×0.95) are
  Vigour's auras on a followed tank. Prvc4XmbdHBaVRKy fight 12 (Cithrel's Fall) is a Helena fight with a Vigour healer,
  and these auras are on Helena.
- Each Dawnbreaker Orb hit of the log is the proof of one touch's hit on the log hit's enemy (`StrikesProofEnemy`). With
  the hit on the enemy drawn, D1fBhVPkwYKXWbpr fight 1 had 181 of 1,231 log hits without an engine hit, and
  XyGpcHjNaAzgk7mW fight 22 576 of 2,064.
- The first heal of Rune of Renewal lands before the rune is on the member, so it has no echo. The engine's echo count
  matches the logs' (40,869 and 40,954).
- A cast of Radiant Blast spends the Beacon in the Dark buff. The blast rolls the Beacon in the Dark proc again, and the
  proc resets Radiant Blast's cooldown.
- The legendary item of Resplendent Dawn has stats of its own.

## Decision

- `VigourPartyBuffTests.Each_Aura_Multiplies_A_Tanks_Hit` finds each aura's log ID in `PartyBuffs`, the catalogue of other
  players' auras.
- `VigourReplayTests.Dawnbreaker_Orb_Hits_Strike_The_Logged_Enemy` checks D1fBhVPkwYKXWbpr fight 1 (1,231 log hits, at
  most 11 unmatched) and XyGpcHjNaAzgk7mW fight 22 (2,064 log hits, at most 7 unmatched).
- `VigourTests.Rune_Of_Renewal_Heals_8_971_Intellect_And_Echoes_35_Percent` has no echo for the rune's first heal.
- `VigourTests.Beacon_In_The_Dark_Resets_Radiant_Blast_And_Gives_The_Next_50_Percent_Crit` checks two rolls of the proc
  and a Radiant Blast cooldown of 0 after the cast.
- `VigourTests.Resplendent_Dawn_Raises_Dawnflare_Heals_The_Runes_And_Shortens_Its_Cast` compares Dawnflare's damage per
  point of Intellect, at 1.5 of the plain hero's.

## Code

- `tests/FellowshipSim.Tests/VigourPartyBuffTests.cs`: `VigourPartyBuffTests.Each_Aura_Multiplies_A_Tanks_Hit`
- `tests/FellowshipSim.Tests/VigourReplayTests.cs`: `VigourReplayTests.Dawnbreaker_Orb_Hits_Strike_The_Logged_Enemy`
- `tests/FellowshipSim.Tests/VigourTests.cs`: `VigourTests.Rune_Of_Renewal_Heals_8_971_Intellect_And_Echoes_35_Percent`,
  `VigourTests.Beacon_In_The_Dark_Resets_Radiant_Blast_And_Gives_The_Next_50_Percent_Crit`,
  `VigourTests.Resplendent_Dawn_Raises_Dawnflare_Heals_The_Runes_And_Shortens_Its_Cast`
- `src/FellowshipSim.Engine/Replay/ProcEvidence.cs`: `ProcEvidence.Evidence.StrikesProofEnemy`
