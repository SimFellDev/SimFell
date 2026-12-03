# 0315. TankFights sims a Helena tank whose hits, heals and absorbs are the test's alone

Status: Accepted

## Context

- A tank's sim with `incoming_damage=true` has the fight's external healing rule (`ExternalHealing`) on.
- Helena's own passive (`TankReducedIncomingDamage`), Toughness's reduction and Shield Slam's Lingering Concussion each
  change the damage of a hit on her.

## Decision

- `TankFights.Simulator` sims a Helena of role `Role.Tank` with the action list `actions=shield_slam`. The fight's damage
  pattern is `TankFights.NoHits` (`incoming_hit=none`).
- A test's schedule runs once per fight, at the start of the first cast, as `IncomingFights` does. It schedules the hits,
  heals and absorbs. With `scripted`, the outcomes of the hits and heals come from a `ScriptedIncomingHits` and a
  `ScriptedHeals`.
- At `FightBegun` the simulator removes `TankReducedIncomingDamage.Aura`. After each completed cast it sets Toughness to 0
  and removes Shield Slam's `LingeringConcussion` from every enemy. Each hit therefore lands whole.

## Code

- `tests/FellowshipSim.Tests/Functional/Harness/TankFights.cs`: `TankFights.Simulator`, `TankFights.NoHits`,
  `TankFights.Options`, `TankFights.Actions`
