# 0393. A profile's stats come from its gear lines, and each stat from its last line

Status: Accepted

## Context

- `GameGearData` has each hero's gear items with their stats at the drop item level, their most tempers and the
  Stamina a temper adds (`GearItem.StatsAt`).
- The build editor sets Stamina, the main stat and the four ratings to the gear's sum when gear is worn
  (`BuildEditor.SetGear`).
- A profile's stat lines are `primary_stat`, `stamina`, `armor`, `crit_rating`, `haste_rating`, `expertise_rating` and
  `spirit_rating`. The last line of a key is its value.

## Decision

- **Parse.** A line of `SimcProfile.Parse` that adds a gear piece sets Stamina, the main stat and the four ratings to the
  sum of the gear read so far (`CharacterBuild.SetGearStats`, from `CharacterBuild.GearTotals`). A stat line sets its own
  stat. Each stat is the value of its last line, so a stat line after the gear overrides that stat alone, and a stat line
  before the gear gives way to it. Armor has no gear sum, so its line alone sets it. A gear line drops the stats an old
  profile's percent lines (`crit`, `haste`, `expertise`, `spirit`) gave.
- **Format.** `SimcProfile.Format` of a build without gear writes the stat lines first. With gear, it writes `armor`
  first and, after the gear lines, a line for each of the six gear stats whose value differs from the gear's sum, so a
  parse of the text has the build's stats.
- **Editor.** `BuildEditor.SetGear` sets the stats with `CharacterBuild.SetGearStats`.

## Code

- `src/FellowshipSim.Core/Import/CharacterBuild.cs`: `CharacterBuild.GearTotals`, `CharacterBuild.SetGearStats`
- `src/FellowshipSim.Core/Import/SimcProfile.cs`: `SimcProfile.Parse`, `SimcProfile.Format`
- `src/FellowshipSim.UI/Build/BuildEditor.cs`: `BuildEditor.SetGear`
- `tests/FellowshipSim.Tests/GearTests.cs`
