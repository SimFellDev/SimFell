# 0138. A damage pattern's spreads are 0 to 2 and its interval sigma is at most 3

Status: Accepted

## Context

A spread s is a uniform roll from 1 − s / 2 to 1 + s / 2. The roll is never below 0 for a spread of 2 or less.

A log-normal interval of sigma 3 has a coefficient of variation of 90. Over the 41 whole-fight files of patch 0.5.1.0,
each fight of equal weight, the default list's lines have gap coefficients of variation within a fight of 0.62 to 2.96,
sigma 0.57 to 1.51 (`pattern-spikes/defaults.txt`).

## Decision

- `IncomingHitLine.Spread` reads `spread` and `interval_spread` from 0 to 2.
- `SimProfile.Spread` reads `damage_spread` and `damage_interval_spread` from 0 to 2.
- `IncomingHitLine.MaxIntervalSigma` is 3.

## Code

- `src/FellowshipSim.Engine/IncomingHitLine.cs`: `IncomingHitLine.Spread`, `IncomingHitLine.MaxIntervalSigma`
- `src/FellowshipSim.Engine/SimProfile.cs`: `SimProfile.Spread`
