# 0383. Xavian's position-dependent effects in a sim

Status: Accepted

## Context

A sim has no positions and no movement.

- Shining Halo's buff is effect 2569 (`GE_Sune_DroppedPulseAoe_SelfBuff`): IncomingDamageMultiplier ×
  `Constants.SelfIncomingDamageMultiplier`, MultiplyCompound, up while Xavian stands in the halo. Combat logs remove and
  apply it as Xavian moves.
- Decree of the Sun's heal is Strength × `AoeHealHealStrengthCoefficient` per pulse on every living party member within
  3000 (`AcquireTargets_AllPartyAndRaidMembers`), preset HeroPhysicalArea (crit, Expertise, healing taken).

## Decision

- `ShiningHalo.Execute` applies `ShiningHalo.Buff` as the halo is cast, and removes it at the halo's end: Xavian
  stands in the halo while it is up.
- `DecreeOfTheSun.Execute` heals every living member of `SimulationContext.Party` at each pulse.

## Code

- `src/FellowshipSim.Core/Heroes/Xavian/Abilities/ShiningHalo.cs`: `ShiningHalo.Buff`, `ShiningHalo.Execute`
- `src/FellowshipSim.Core/Heroes/Xavian/Abilities/DecreeOfTheSun.cs`: `DecreeOfTheSun.Execute`
