# 0032. A player's delay to cast after a channel is log-normal, measured from Rime fights

Status: Accepted

## Context

- In game, a spell queued during the global cooldown or a cast time goes off as it ends. In the combat logs such a cast
  follows a cast time almost at once and follows the global cooldown by the server frame it falls in.
- Nothing is queued out of a channel, so the player reacts. The logs' delays after a channel have a long tail a normal
  distribution does not fit.
- `tests/ReactionTimeTests` measured the delays after a channel over 29 Rime fights of patch 0.5.0.0.

## Decision

- `ReactionDelays` models a player's delay in casting after a hold as SimulationCraft's `channel_lag` does.
- `ReactionDelays.Measured` has no delay after the global cooldown or a cast time (median 0, sigma 0), and a channel
  median of 0.171 seconds with a sigma of 0.89, from the 29 Rime fights of patch 0.5.0.0.
- `ReactionDelays.Delay` returns the median times e^(sigma z) for two uniform numbers in [0, 1), with z standard normal
  by Box-Muller. A sigma from a quartile spread is ln(Q3 / Q1) / 1.349.

## Code

- `src/FellowshipSim.Core/Engine/ReactionDelays.cs`: `ReactionDelays`, `ReactionDelays.Measured`, `ReactionDelays.Delay`
- `src/FellowshipSim.Core/Engine/Outcomes.cs`: `IOutcomeSource.ReactionDelay`
