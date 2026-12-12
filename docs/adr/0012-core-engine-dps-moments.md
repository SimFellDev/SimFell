# 0012. A run's DPS moments merge in chunk order

Status: Accepted

## Context

A run's fights are in chunks on several threads, or in several processes such as the browser app's web workers. A
floating-point sum depends on its order.

## Decision

- `DpsMoments` holds the fights' count, mean and `SquaredDeviations` (JSON `m2`), the sum of squared deviations from
  the mean (Welford's). The margin of error is at 95% confidence.
- `DpsMoments.Merge` combines these fights with another's, after them, by Chan's parallel formula.
- A run merges its chunks in chunk order, so its moments are bit-identical on any number of threads and in any process.

## Code

- `src/FellowshipSim.Core/Engine/DpsMoments.cs`: `DpsMoments`, `DpsMoments.Merge`
