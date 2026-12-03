# 0038. The typical fight is a sampled fight rolled again from its seed

Status: Accepted

## Context

- The typical fight is known only once every fight of a run is done.
- Each fight has the seed first seed + its index in the run.

## Decision

- `MonteCarloChunk.SampleFight` holds a sampled fight for the typical fight: its damage, aura spans, casts and Spirit
  Points, and the hero's health share at the start of each second. `Health` is null for a fight at full health throughout.
- `MonteCarloResult.TypicalFight` is the index in the run of the sampled fight nearest the mean damage. Its seed is the
  first seed plus the index. It is null for a run of no fights.
- A run's own fights keep no hits. `MonteCarloSimulator.RollFight` fights fight i of a run again with its seed, for its
  casts and hits.
- `MonteCarloResult.Casts` are the casts of the typical fight. A run asked to roll the typical fight has them from
  `RollFight`. Any other run has them as the run fought the fight.
- `MonteCarloResult.Hits` are the hits of the typical fight rolled with dice by `RollFight`. They are empty for a run not
  asked to roll it.

## Code

- `src/FellowshipSim.Core/Engine/MonteCarloSimulator.cs`: `MonteCarloSimulator.RollFight`, `MonteCarloResult.TypicalFight`,
  `MonteCarloResult.Casts`, `MonteCarloResult.Hits`
- `src/FellowshipSim.Core/Engine/MonteCarloChunk.cs`: `MonteCarloChunk.SampleFight`
