# 0036. A sim's Spirit timeline has a mean, a typical fight and a maximum

Status: Accepted

## Context

Fights of one sim end at different times, so the number of fights still going falls over the run.

## Decision

`SpiritTimeline` gives the sim's Spirit Points at the start of each second. `Mean` is over the fights still going at
that second. `Typical` is one typical fight: the sampled fight nearest the mean damage. `Max` is the hero's most Spirit
Points.

## Code

- `src/FellowshipSim.Core/Engine/SpiritTimeline.cs`: `SpiritTimeline`
