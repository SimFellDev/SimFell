# 0005. Boss DPS and the group damage share count only the seconds and health that apply

Status: Accepted

## Context

- In a fight of bosses alone, or with no boss, the DPS to bosses equals the mean DPS.
- A hero's damage past an enemy's lost health is no part of the group's damage.
- Sums of party damage have rounding.
- A training dummy's health falls with time.

## Decision

- `ReportTotals.BossFightDamage` is the damage to every enemy while a boss is in combat, added up.
- `ReportTotals.PartyDamage` is the party's damage. `ReportTotals.HeroPartyDamage` is the hero's damage to each enemy up to
  the health that enemy lost, added up.
- `MonteCarloResult.BossDps` is the DPS to bosses over the seconds a boss was in combat, pooled over every fight.
  `MonteCarloResult.BossFightDps` is the DPS to every enemy over the same seconds. Each is set only when
  `MonteCarloSimulator.BossFighting` holds: boss seconds above 0 and below 99.9% of the fights' length. Otherwise each is 0.
- `MonteCarloResult.GroupDamageShareBossFights` and `MonteCarloResult.GroupDamageShareTrash` split `GroupDamageShare` by
  enemy. Boss-fight enemies are those of a pull with a boss in it, or of a pull entering combat while a boss is in combat.
  The trash share has the other enemies. Each is null for training dummies and for fights with no such enemies.
- `GroupDamageShareTrash` is null when the trash party damage is not above 1e-9 of the party damage. A dungeon of boss
  fights alone has no trash share.
- `MonteCarloSimulator.TrainingDummyHealth` is 100,000,000 for every training dummy. Its size sets damage-to-health ratios
  alone.

## Code

- `src/FellowshipSim.Core/Engine/MonteCarloSimulator.cs`: `MonteCarloResult.BossDps`, `MonteCarloResult.BossFightDps`,
  `MonteCarloResult.GroupDamageShareBossFights`, `MonteCarloResult.GroupDamageShareTrash`,
  `MonteCarloSimulator.BossFighting`, `MonteCarloSimulator.TrainingDummyHealth`
- `src/FellowshipSim.Core/Engine/MonteCarloChunk.cs`: `MonteCarloChunk.ReportTotals.BossFightDamage`,
  `MonteCarloChunk.ReportTotals.PartyDamage`, `MonteCarloChunk.ReportTotals.HeroPartyDamage`
