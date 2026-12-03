# 0077. Decision traces cost a sim nothing and read older saved traces

Status: Accepted

## Context

The APL Debugger keeps every decision of one fight, and a sim runs the same decisions with no trace. Saved traces from
before the party had health have no health, max health, absorb or party values.

## Decision

- `AplProgram` runs `IAplDecisionTrace` as a struct type argument, so the sim's decisions (`NoDecisionTrace`) compile to
  no calls.
- `AplHeroState.Health`, `AplHeroState.MaxHealth`, `AplHeroState.Absorb` and `AplHeroState.Members` are nullable with a
  default of null, for a trace saved before the party had health.

## Code

- `src/FellowshipSim.Core/APL/Debugging/IAplDecisionTrace.cs`: `IAplDecisionTrace`
- `src/FellowshipSim.Core/APL/Debugging/AplHeroState.cs`: `AplHeroState`
