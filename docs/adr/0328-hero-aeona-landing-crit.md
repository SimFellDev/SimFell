# 0328. Aeona's abilities read a landing hit's crit from its Hit event

Status: Accepted

## Context

A hit's `Hit` event is raised just before its `onLanded` callback. The `onLanded` callback has the damage dealt and no crit
flag, and the Chrona a hit gains depends on its crit.

## Decision

- `AeonaAbility` keeps `_landingCrit` from each `Hit` event, and `AeonaAbility.DealReported` passes it to `Dealt` as the hit
  lands.
- `TimeShard` keeps its own `_landingCrit` the same way, and `TimeShard.OnLanded` reads it for the Chrona gain and
  `TimeShard.Landed`.

## Code

- `src/FellowshipSim.Core/Heroes/Aeona/Abilities/AeonaAbility.cs`: `AeonaAbility._landingCrit`, `AeonaAbility.DealReported`,
  `AeonaAbility.Dealt`
- `src/FellowshipSim.Core/Heroes/Aeona/Abilities/TimeShard.cs`: `TimeShard._landingCrit`, `TimeShard.OnLanded`
