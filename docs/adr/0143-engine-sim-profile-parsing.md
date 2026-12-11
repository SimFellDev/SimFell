# 0143. SimProfile parses a whole profile with every line number kept, and reports one problem per bad line

Status: Accepted

## Context

A sim's profile is one `.simc` text: the character's lines and action list, the sim settings, and a dungeon fight's
`DungeonProfile` lines, in any order. The Sim page writes every option into it, and the language server and the Sim page's
cards show each problem on its own line of that text.

## Decision

- `SimProfile` reads the lines in any order. The last line of a setting wins, a `dungeon=` line starts a dungeon, and the
  last dungeon is the profile's. `SimProfile.Format` writes the character lines, the settings, the dungeon, then the action
  list, with the party's blocks after the settings and the `incoming_hit` lines after the party's.
- A dungeon fight has `dungeon=`, `difficulty=`, `time_limit=` and `pull.X=` lines in place of `duration` and `targets`:
  its time limit is each fight's length and its pulls set the enemies. `SimProfile.SettingKeys` has the setting keys the
  text has, `dungeon` for the dungeon's lines. A missing setting is the `SimSettings` default, with
  `SimProfile.DefaultIterations` and `SimProfile.DefaultDurationSeconds`.
- A missing `enemy_difficulty` is `FightOptions.DefaultEnemyDifficulty` (Eternal 38), and a dungeon's missing `difficulty`
  is `DungeonProfile.DefaultDifficulty` (Eternal 14). On the scales of patch 5.2.0, 38 has the enemy damage nearest to the
  default of the patch before (173.77 and 175.45), and 14 has the health scale nearest to the dungeon default of the
  patch before (59.22 and 58.26).
- A `party_member=` line starts a party member's block up to the next `party_member` line. The hero's lines go above the
  first.
- `SimProfile.PatternSettings` is declared before `SimProfile.SettingNames`, because `SettingNames`' static initializer
  reads it through `PatternSettingNames`.
- `SimProfile.Parse` splits the text into character and dungeon parts. Each part keeps every line number, a line of the
  other part being blank in it, so a `FormatException` names the right line of the text.
- `SimProfile.Parse` attaches a comment to the line right under it. A comment with a blank line under it, or after the last
  line, goes with the line above it.
- `SimProfile.Parse` takes `checkHeroRole` false for a text of settings alone: `SimProfile.Problems` gives that text a
  stand-in hero, so the stand-in hero's role gives no problem.
- `SimProfile.Problems` blanks each bad line and reads the text again. It stops at the `SimcProfile.NoHeroProblem` error,
  because without a hero every character line has that problem.
- `SimProfile.Problems` adds a problem of the whole dungeon only when every dungeon line was read. A dungeon with a bad
  line blanked can lack that line's value, so its whole-dungeon problem would be false. The settings are read after it.
- `SimProfileProblem.Line` is the line number from 1 in the `.simc` text, and null for a problem of the whole dungeon.

## Code

- `src/FellowshipSim.Engine/SimProfile.cs`: `SimProfile`, `SimProfile.Format`, `SimProfile.SettingKeys`,
  `SimProfile.PatternSettings`, `SimProfile.SettingNames`, `SimProfile.Parse`, `SimProfile.Problems`
- `src/FellowshipSim.Core/Engine/FightOptions.cs`: `FightOptions.DefaultEnemyDifficulty`
- `src/FellowshipSim.Core/Dungeons/DungeonProfile.cs`: `DungeonProfile.DefaultDifficulty`
- `src/FellowshipSim.Engine/SimProfileProblem.cs`: `SimProfileProblem.Line`
