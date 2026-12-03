# 0203. The build editor reads old builds and keeps the hero's unmodeled parts

Status: Accepted

## Context

- A build made before builds held their gear has its relics, legendary and weapon and no gear pieces.
- A build's stats from an old profile likely count bonuses twice.
- Worn gear gives the raw stats. A log's maximum health holds for the log's gear alone.
- A sim lists a legendary or weapon the engine does not model as not modeled.

## Decision

- `BuildEditor.Piece` falls back to `BuildEditor.Implied` for a build with no gear: its relics, legendaries and weapon
  are pieces in their slots at their most tempers.
- `BuildEditor.SetGear` replaces the raw stats with the sum of the worn pieces' stats, takes the relics, legendary and
  weapon from the pieces, and sets `MaxHealth` to 0.
- `BuildEditor.StatsFromOldProfile` is true for a build whose stats came from an old profile.
- `BuildEditor.RemoveUnknown` keeps every talent of the tree for a hero the engine does not have yet, and keeps a
  legendary or weapon of the hero's the engine does not model.

## Code

- `src/FellowshipSim.UI/Build/BuildEditor.cs`: `BuildEditor.Piece`, `BuildEditor.Implied`, `BuildEditor.SetGear`,
  `BuildEditor.StatsFromOldProfile`, `BuildEditor.RemoveUnknown`
