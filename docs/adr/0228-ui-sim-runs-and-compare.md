# 0228. Sim runs, their baseline and the margin of a difference

Status: Accepted

## Context

A compare or a finder runs several builds and shows each against a baseline. Each run's mean DPS has a 95% margin
(`SimResult.Margin`). Saved sims from earlier versions lack their settings.

## Decision

- `Sim.Enqueue` queues the runs as one job: each run's sim in turn, saved together with the first run as the baseline.
  Each run's sim is its profile text alone.
- `RunsResult.BaseName`: a finder's baseline is the run labelled Current build. A compare's baseline is its first row,
  shown as Baseline.
- `RunsResult.DifferenceMargin` is the 95% margin of the difference between a run's mean DPS and the baseline's: the
  square root of the sum of the two runs' squared margins.
- `RunsResult.Settings` holds every run's `SimSettings`. It is null for a sim saved before the settings were kept.
- `ModesTab.PickedAsync`: the sim runs the picked action list with the editor's edits applied and unsaved to the stored
  list.
- `ResultNav.BackToEditor` leaves the Sim page's editor as it was left, because a result's build loads into the editor
  only from a run's Load button.

## Code

- `src/FellowshipSim.UI/Pages/Sim.razor`: `Sim.Enqueue`
- `src/FellowshipSim.UI/Jobs/RunsResult.razor`: `RunsResult.BaseName`, `RunsResult.DifferenceMargin`,
  `RunsResult.Settings`
- `src/FellowshipSim.UI/Pages/ModesTab.razor`: `ModesTab.PickedAsync`
- `src/FellowshipSim.UI/Jobs/ResultNav.razor`: `ResultNav.BackToEditor`
