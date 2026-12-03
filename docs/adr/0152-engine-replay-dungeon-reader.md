# 0152. The dungeon reader builds a dungeon profile from a fight's contacts and deaths

Status: Accepted

## Context

- In the log's contact events the x and y are the placement's y and x.
- The deaths table also lists the party's NPCs, such as a summoned Sibling of Earth.
- The `enemy_deaths` table names an enemy with its instance number appended, for example "Frozen Remnant 2".
- FellowshipLogs report T2qLPpmMkrAtJ9B1, fight 18, against the game data placements of Cithrel's Fall: the largest
  distance between two placements of one pack is 1200 units. A tank's first hit on a pack is next to its placements, and
  enemies dragged before that tank's first hit are far from them.
- FellowshipLogs report Ab1yCxVcNBHPz6t8, fight 7, is a 26 minute run. Its 125 enemies are 92 lines at 2 seconds, 121
  lines when a line's enemies have identical times, and 69 lines when a line is a pull's enemies of one creature. At 2
  seconds its 52 pulls' last deaths are 8 seconds early in all, since a line has the mean of its enemies' deaths.
- A fight of longer pulls has length variance.

## Decision

- `DungeonReader` builds a `DungeonProfile` from a fight with one player's damage events
  (`FellowshipLogsReports.GetDungeonFightAsync`) or a whole-fight file (`WholeFight.ToDungeonFight`, `contact_player` JSON
  null).
- Enemies come from `enemy_contacts` and `enemy_deaths`, taken from the fight's `enemyNPCs` by actor. Trailing digits and
  spaces are trimmed from a death's name.
- The reader swaps the log's x and y before comparing with the game data placements.
- An enemy takes the nearest free placement of its creature within `DungeonReader.PlacementRange` (4000 units) of its
  first contact. Else it takes a free placement in a pack another enemy took within `PackOpenSeconds` before. Else it is
  a spawn; spawns of one creature within `SpawnSeconds` form one group.
- `DungeonPacks.Spacing` (1200 units) is the largest distance between two placements of one pack.
- Each pack and spawn group is a pull numbered by its first contact. A pull starting while earlier pulls are in combat
  joins the pull before it with `pull_with` at the start offset. The last pull with a Boss rank creature is final.
- Enemies of one creature within `DungeonReader.LineSeconds` (2) in both first contact and death form one group with the
  mean of each. Each boss is its own group. An enemy whose gameID has no creature is left out and named in the dungeon
  comment.
- Difficulty is the Eternal level of `difficultyLevel` (`DifficultyScaling.WithDifficulty`), and the name is
  `gameZone`'s.
- The time limit is `DungeonReader.TimeLimitShare` (1.5) of the run length, and at least
  `DungeonProfile.DefaultTimeLimitSeconds`, so a fight of longer pulls still ends before its time limit.
- Affixes are the fight's `dungeonstart` affixes the engine models (`DungeonAffix.All`), with each Anomalous Orb line a
  priority target (`priority=1`).

## Code

- `src/FellowshipSim.Engine/Replay/DungeonReader.cs`: `DungeonReader`, `DungeonReader.PlacementRange`,
  `DungeonReader.PackOpenSeconds`, `DungeonReader.SpawnSeconds`, `DungeonReader.LineSeconds`,
  `DungeonReader.TimeLimitShare`
- `src/FellowshipSim.Engine/Replay/DungeonPacks.cs`: `DungeonPacks.Spacing`, `DungeonPacks.Of`
