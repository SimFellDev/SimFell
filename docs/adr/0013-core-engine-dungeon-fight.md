# 0013. A dungeon fight's enemy IDs, targeting, joins and estimates

Status: Accepted

## Context

A dungeon fight runs the pulls of `DungeonProfile.RunOrder`. A pull's enemies enter combat at their group's
`first_seen` and die by their group's `dies`, whatever the hero does. Affixes spawn enemies of no pull of the dungeon
text. The action lists read estimates of the next trash pull, the next boss and the fight's end.

## Decision

- `DungeonFight` gives every enemy, an affix's included, the dungeon's `DifficultyLevel`, beside the max health it multiplies.
  Vigour's Dawnbreaker Orb reads the creature's own health from the two.
- `DungeonFight._enemyIds` gives each pull's enemies an ID by the pull's place in the dungeon text: 1001 for the first
  pull, 1002 for the second, and so on.
- `DungeonFight.AffixPullName`, "(affix)", names the pull of the enemies the affixes spawn in a run. It is no valid pull
  name, so no pull of the dungeon text has it.
- `DungeonFight.Spawn` orders a pull's groups by priority, so the priority targets come after the pull's other enemies
  and the hero starts on one of the others.
- `DungeonFight.Spawn` with a `pull_with` percent fires the join at the share of the pull's duration where its enemies'
  average health falls to that percent (`DungeonPull.DurationShareAtHealth`).
- `DungeonFight.Fight`: after a stretch with no enemy in combat the hero has no target, so it takes an enemy in combat,
  preferring one that is no priority target.
- `DungeonFight.Fight`: enemies entering at the time of the first one enter before the hero acts.
- `DungeonFight.Demising`: a run's enemies are all dead once none is in combat and none is still to enter. The
  `after_deaths` and `after_deaths_total` counts are of the pull's or the run's enemies, those still to enter included.
- `DungeonFight.Run`: a pull after downtime starts with every member alive at full health, and a wipe's revival still to
  come happens at that point. A chained pull keeps the health and deaths of the pull before it.
- `DungeonFight.Estimate` sets the next trash pull's start, the next boss's start and the fight's end from the current
  run's enemies left (in combat and still to enter), the pulls not yet joined, the downtime and the pulls left, each at
  its last enemy's death.

## Code

- `src/FellowshipSim.Core/Engine/DungeonFight.cs`: `DungeonFight._enemyIds`, `AffixPullName`, `Spawn`, `Fight`,
  `Demising`, `Run`, `Estimate`
