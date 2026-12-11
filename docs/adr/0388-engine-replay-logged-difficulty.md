# 0388. A logged level 1 is Eternal 1 in game modes 5 and 6 alone

Status: Accepted

## Context

- Game data, build 27271866: `difficultyScaling` has the difficulties 1 to 50, Eternal 1 to 50. `dungeonDifficultyScaling`
  has Casual 1 (health and damage 1.0), and Pinnacle 14, 19 and 27 with the Eternal numbers. Level 1 is therefore the one
  level with two scales: 2.6 in Eternal and 1.0 in Casual. The `gameMode` values in the game binary (0x14524E070) are 0 Other, 1 QuickPlay, 2 to 4 Adventure
  (Beginner, Experienced, Hardcore), 5 Eternal and 6 Pinnacle.
- FellowshipLogs, 120 reports of zone 5 (log version 10): a `dungeonstart` event has `gameMode` 2, 3 or 4 at level 1
  alone (507 runs) and `gameMode` 5 at levels 1 to 20 (989 runs). Report ZX3zLJKp4fYc6yHF fight 16 is at level 2 with
  `gameMode` 5. In the fights of data/fights before patch 5.2.0 `gameMode` is 0.

## Decision

- `LoggedDifficulty.RowOf` gives the `DifficultyLevel` of a logged level and game mode: null at level 1 in any mode other
  than `LoggedDifficulty.EternalGameMode` and `LoggedDifficulty.PinnacleGameMode`, and otherwise the level's `DifficultyScaling` row.
- `LoggedDifficulty.Of` is null in `LoggedDifficulty.OtherGameMode` and otherwise `RowOf`. A log from before patch 5.2.0
  has the levels of an earlier table: level 47 had a damage scale of 175.45, and has 266.94 in this one.
- The dungeon reader and the pattern reader throw `ArgumentException` for a null `Of`, and `FightImport` gives
  `LoggedDifficulty.Problem` as `ImportedProfile.Problem`.
- A replay script has the level of `RowOf`. With none the engine reads a health scale of 1.0, Casual's. Dawnbreaker Orb's
  damage is the one value of a replay with that scale in it. Its engine damage over its logged damage in two old-patch
  fights is 0.96 and 0.97 with `RowOf` and 4.79 and 4.84 at 1.0 (Prvc4XmbdHBaVRKy fight 12, 7Zmfx9gq6HjvThzc fight 2).

## Code

- `src/FellowshipSim.Engine/Replay/LoggedDifficulty.cs`: `LoggedDifficulty.Of`, `LoggedDifficulty.RowOf`,
  `LoggedDifficulty.Problem`, `LoggedDifficulty.EternalGameMode`, `LoggedDifficulty.PinnacleGameMode`, `LoggedDifficulty.OtherGameMode`,
  `LoggedDifficulty.CasualLevel`
- `src/FellowshipSim.Logs/FellowshipLogsReports.cs`: `FellowshipLogsReports.GetDungeonFightAsync`
