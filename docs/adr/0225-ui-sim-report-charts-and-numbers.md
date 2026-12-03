# 0225. Chart axes and number formats of the sim report and job progress

Status: Accepted

## Context

The sim report's charts are SVG drawings 1000 units wide with HTML labels placed by percent. Numbers written into CSS
need a `.` decimal separator whatever the visitor's culture.

## Decision

- `SimJobResult.Dps` shows three significant figures below 100, so a small margin is not shown as 0. From 100 it shows
  whole numbers.
- `SimJobResult.CountTop` is `Nice`'s top in whole fights per quarter, so each axis tick of the distribution chart is a
  whole count.
- `SimJobResult.Share` holds the mean label 15% from each end of the distribution axis (clamped to 15 to 85), so it
  stays clear of the min and max labels.
- `SimJobResult.SpiritTop` rounds the most Spirit Points up to a multiple of 40, so the Spirit chart's quarters fall on
  round numbers.
- `SimJobResult.TimeAxis` places each label at its own time along the chart (`X`), so a fight that does not end on a
  label keeps its labels over their seconds.
- `JobProgress.Percent` is whole percent formatted with `CultureInfo.InvariantCulture`, because the progress bar's CSS
  width uses it.

## Code

- `src/FellowshipSim.UI/Jobs/SimJobResult.razor`: `SimJobResult.Dps`, `SimJobResult.CountTop`, `SimJobResult.Share`,
  `SimJobResult.SpiritTop`, `SimJobResult.TimeAxis`
- `src/FellowshipSim.UI/Jobs/JobProgress.razor`: `JobProgress.Percent`
