# 0154. Engine state capture reads the current hit and leaves cooldown state untouched

Status: Accepted

## Context

- A hit check runs inside `ResolveHit` or `Land`, so the hit being released or landed is the current one.
- An ability that never started its cooldown has no cooldown state. `CooldownOf` creates one.

## Decision

- `EngineState.Capture` takes `ctx.CurrentHit` as the pending hit.
- `EngineState.Capture` reads each cast's cooldown with `Hero.FindCooldown`. `FindCooldown` creates no state.

## Code

- `src/FellowshipSim.Engine/Replay/EngineState.cs`: `EngineState.Capture`
