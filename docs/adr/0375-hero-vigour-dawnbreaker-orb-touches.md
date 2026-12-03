# 0375. Dawnbreaker Orb's touches come at a rate from the combat logs

Status: Accepted

## Context

Ability 992 has the tooltip text: "Conjure an orb of light that slowly travels forward, healing all allies it touches [...]
and damaging enemies [...]. Each ally and enemy touched by Dawnbreaker Orb generates 8% of a Radiant Rune." The sim has no
positions.

Combat logs, over the 3,038 casts of the 24 Vigour slices of the patch, each Vigour with the legendary Light's Reverence
(`data/research/tank-healer/wp15-vigour/orb-offsets.txt`), have the orb's heals and hits by seconds after the cast:

- the outward pass to 2.75 s;
- few heals and hits from 2.75 s to 4.25 s;
- the return from 4.25 s: 2.75 s and `PingPong.AtPivotWaitTime` 1.5;
- 5 heals and 4 hits a quarter second from 7.25 s.

game-data-authority: the return's touches generate no rune (the `ReturnTraveling` test). Light's Reverence's return has
×1.25 healing and damage.

The replay's `HealMatchSeconds` is 0.1.

The orb's damage scale (effect 1311) has the enemy's difficulty health scale in its divisor.

## Decision

- Each cast has a touch every `DawnbreakerOrb.TouchSeconds` (0.1 s) while the orb is out. A touch heals a draw of members
  (`Ability.AreaMembers` over `IOutcomeSource.SelectMembers`: the log's members in an exact replay) and hits enemies, each
  hit a roll of `DawnbreakerOrb.OrbHitProcKey` while the rolls succeed (the log's hits in an exact replay). 0.1 s
  equals the replay's `HealMatchSeconds`, so each log heal has a touch.
- `DawnbreakerOrb.ReturnPass` is Light's Reverence: the orb returns, with the ×1.25 in `DawnbreakerOrb.PowerMultipliers`.
- `DawnbreakerOrb.ReturnSeconds` (2.25) is the time the return adds to `Constants.OrbLifetime`, and
  `DawnbreakerOrb.LifetimeSeconds` adds it with `ReturnPass`.
- `DawnbreakerOrb.ReturnStartSeconds` (4.25) is the second after the cast when the return starts. A touch from then on
  gains no rune.
- The heals and hits a touch are `HealsPerCast` and `HitsPerCast` over the touches of `Constants.OrbLifetime` +
  `ReturnSeconds`. A lifetime without the return therefore has fewer touches at the same rate.
- Each hit's enemy is a draw on the fight's dice (`SimulationContext.Rng`). In an exact replay
  `IOutcomeSource.ChooseTarget` takes the log's enemy hit at that moment, or the drawn enemy on a tie.
- `Vigour.ReplayReadsDifficulty` is true because `DawnbreakerOrb.DamageScale` reads the enemy's difficulty.

## Code

- `src/FellowshipSim.Core/Heroes/Vigour/Abilities/DawnbreakerOrb.cs`: `DawnbreakerOrb.TouchSeconds`,
  `DawnbreakerOrb.ReturnSeconds`, `DawnbreakerOrb.ReturnStartSeconds`, `DawnbreakerOrb.ReturnPass`,
  `DawnbreakerOrb.LifetimeSeconds`, `DawnbreakerOrb.Execute`, `DawnbreakerOrb.Touch`, `DawnbreakerOrb.DamageScale`
- `src/FellowshipSim.Core/Heroes/Vigour/Vigour.cs`: `Vigour.ReplayReadsDifficulty`
