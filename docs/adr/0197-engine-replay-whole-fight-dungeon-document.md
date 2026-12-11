# 0197. A whole-fight file gives the document of a dungeon fight

Status: Accepted

## Context

- `DungeonReader.FromFight` reads the document of `FellowshipLogsReports.GetDungeonFightAsync`.
- A whole-fight file has every party member's events.
- A `dungeonstart` event's `encounterID` is the dungeon's game data ID and the ID of a `gameZone`. Cithrel's Fall is 7 in
  both.

## Decision

`WholeFight.ToDungeonFight` builds a document with the members of `GetDungeonFightAsync`'s document:

- `contact_player` is JSON null. The contacts are every party member's.
- `enemy_contacts` is each enemy instance's first damage event with any party member, dealt or taken, with the enemy's
  `x` and `y` there, and its last such event. An event with no enemy position starts no contact.
- `enemy_deaths` is each `death` event on an enemy of the fight's `enemyNPCs`.
- `fight.difficultyLevel` and `fight.gameZone` are the file's. In a file with neither, they are the `dungeonstart`
  event's `level`, and its `encounterID` with its `name`.
- `affixes` is the `dungeonstart` event's, and `fight.gameMode` its `gameMode`.
- A file with no fight, actors, events, difficulty level or zone throws `ArgumentException`.

## Code

- `src/FellowshipSim.Engine/Replay/WholeFight.cs`: `WholeFight.ToDungeonFight`
