# 0124. An affix sees one dungeon fight through AffixRun

Status: Accepted

## Context

A dungeon affix acts on one dungeon fight: on the hero, on enemies of the dungeon's text and on enemies the affix adds
itself. The hero of a sim fights one fight after another, so a change an affix makes to the hero lasts into the next fight
unless the affix undoes it. A log's `dungeonstart` event has the run's affixes by game ID. A replay builds its hero from
the log, and the log has no aura for an affix's lasting change to the hero (Ultimatum's cooldown reduction).

## Decision

- `DungeonAffix.Id` is the affix's game ID. It is the same ID as the `affixes` of a log's `dungeonstart` event, and
  `DungeonAffix.ById` finds an affix by it.
- `AffixRun.EnemyEntered` is raised for each enemy entering combat: an enemy of the dungeon's text and an enemy an affix
  spawned through `AffixRun.Spawn`.
- `AffixRun.Spawn` takes an `AffixSpawn`: the enemy's name, its hit points before the difficulty's scale
  (`DungeonFight.SpawnByAffix` multiplies them by the dungeon's health scale), the seconds until it dies, its priority
  and its Spirit Points. It returns null when no run is in progress.
- `AffixRun.Ended` is raised as the fight ends. Each affix undoes there what it did to the hero, because the same hero
  fights the next fight (`Ultimatum.Begin`, `AnomalousOrbs.Begin`).
- `DungeonAffix.ApplyToHero` applies the affix's lasting change to the hero when the log has no aura for it. A replay
  applies it to the hero it builds. The base method does nothing, for an affix with no such change.

## Code

- `src/FellowshipSim.Core/Dungeons/Affixes/AffixRun.cs`: `AffixRun.EnemyEntered`, `AffixRun.Spawn`, `AffixRun.Ended`
- `src/FellowshipSim.Core/Dungeons/Affixes/AffixSpawn.cs`: `AffixSpawn`
- `src/FellowshipSim.Core/Dungeons/Affixes/DungeonAffix.cs`: `DungeonAffix.Id`, `DungeonAffix.ApplyToHero`
- `src/FellowshipSim.Core/Engine/DungeonFight.cs`: `DungeonFight.SpawnByAffix`
