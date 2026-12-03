# 0291. HeroAccuracyTests takes its fights, runs and threads from environment variables

Status: Accepted

## Context

`HeroAccuracyTests` measures one hero over every downloaded fight of `GamePatch.Current`: an exact replay and a free-dice
run of each of the hero's players, then totals, calibration per damage ID and the most common issues. A calibration's
target range is 0.98 to 1.02.

## Decision

- `ACCURACY_HERO` names the hero. Without it the test does nothing.
- `ACCURACY_LABEL` is the label of data/accuracy/<Hero>/<label>.txt and .json, by default the time (yyyyMMdd-HHmmss). With a
  saved baseline.json beside it, the headline numbers print next to the baseline's.
- `ACCURACY_FREEDICE_ITERATIONS` is the free-dice runs per fight, default 100, 0 for none. `ACCURACY_THREADS` is their
  threads, default 8.
- `ACCURACY_FIGHTS` is a comma-separated list of <report>#<fight>, and limits the test to those fights.
- `HeroAccuracyTests.Calibration` marks a row with " *" when the row has `HealthMeasure.TargetShare` (1%) of its section's
  total or more and its calibration is outside `HealthMeasure.OnTarget`'s range.

## Code

- `tests/FellowshipSim.Tests/HeroAccuracyTests.cs`: `HeroAccuracyTests.Hero_Accuracy_Over_Current_Patch_Fights`,
  `HeroAccuracyTests.Calibration`
