# 0343. Grim Carve's spins and Bloodbound Spirit's pulses are scheduled at fixed times from the cast

Status: Accepted

## Context

- Combat logs: Grim Carve's spins land 0.17-0.24s, 0.64-0.71s and 1.14-1.21s after the cast, not hasted.
- Bloodbound Spirit pulses 5 times, 0.035s, 1.535s, 3.035s, 4.535s and 6.035s after the cast, whatever the Haste.
  Spirit of Heroism adds 30% Haste during it.
- Every Bloodbound Spirit pulse has the damage, crit chance and crit power of the first. The first comes after the
  buffs the cast grants as it completes (Accursed Trophy's Drakheim's Absolution).

## Decision

- `GrimCarve.FirstSpinSeconds` (0.167) and `GrimCarve.SpinIntervalSeconds` (0.467) are the earliest usual times in the
  combat logs, so a replay never releases a spin after its log time.
- `BloodboundSpirit.Execute` schedules `BloodboundSpirit.Pulses` pulses at `FirstPulseSeconds + i x AbilityPeriod`.
  The first pulse computes `SimulationContext.HitNumbers` once, and every pulse deals it with `snapshot: true`.

## Code

- `src/FellowshipSim.Core/Heroes/Gunde/Abilities/GrimCarve.cs`: `GrimCarve.FirstSpinSeconds`, `GrimCarve.SpinIntervalSeconds`, `GrimCarve.Execute`
- `src/FellowshipSim.Core/Heroes/Gunde/Abilities/BloodboundSpirit.cs`: `BloodboundSpirit.Execute`, `BloodboundSpirit.Pulse`
