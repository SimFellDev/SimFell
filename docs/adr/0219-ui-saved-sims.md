# 0219. A saved sim has a summary file beside its result

Status: Accepted

## Context

A finished sim's file is several MB. Lists of sims show each sim's title, favorite mark and headline values.

## Decision

- `SimResultLibrary` stores each finished sim as `results/<job id>.json` in the `IBlobStore`, with its
  `SavedSimSummary` at `<job id>.summary.json`, and lists read the summaries alone. Past `Keep` (`DefaultKeep`, 20), the
  oldest sims go as new ones come, all but the favorites. A visitor reads only their own sims.
- `SavedSimSummary` has the sim's own `Title` and `Favorite`, so renaming or favoriting writes the summary alone.
  `MeanExternalHealingRequired`, `MeanDtps`, `MeanHps` and `DeathsAFight` are the result's values. They are null in a
  result with none: a DPS hero's sim, or a sim saved before they were recorded.
- `SavedSim`: a compare or finder sim has `Runs`, the first being the baseline, and `SavedSim.Profile` and
  `SavedSim.Result` are then the first run's. A `Favorite` sim stays when the library drops the oldest.
  `SavedSim.Settings` is null for a sim saved before settings were kept.

## Code

- `src/FellowshipSim.UI/Services/SimResultLibrary.cs`: `SimResultLibrary`, `SimResultLibrary.Keep`
- `src/FellowshipSim.UI/Services/SavedSimSummary.cs`: `SavedSimSummary`
- `src/FellowshipSim.UI/Services/SavedSim.cs`: `SavedSim`
