# 0366. LifePetal heals each tick at the petal's wane and picks the member again

Status: Accepted

## Context

- Life Petal is ability 1072: 2 charges of 60 s, 79 Mana. Each tick is effect 1472 (`HeroMagicalDirect`), logged as 1072.
- Game data `BP_Mosse_HealingAoeTotem_TotemAoeActor`: a tick heals Lerp(1, `LowestPossibleHealScale`, clamp(elapsed /
  `LifeTime`, 0.01, 1)) of the full heal (`Get Heal Scale Based On Elapsed Time` 187 to 407). Ticks come every 2 s / Haste
  (529 to 781) over 14 + 0.5 / Haste seconds (lifespan graph 3617 to 3858): 7 ticks at no Haste.
- Each tick picks its ally again (`RemainingHealthActorSet`, 3058).
- `BurstHealReduceExponentialPerTick` 0.85 is read by no node.
- Nettle to the Petal (talent 176) gives each live Life Petal one full tick at each Nettlebolt damage event. Symbiosis gives
  each a tick of 0.25 power. Game data: both extra ticks read the time scale and move nothing.

## Decision

- `LifePetal.Sprout` begins a hasted `PeriodicEffect` of `Constants.LifeTime` + `LifePetal.LifespanPadSeconds` (0.5) /
  Haste seconds at `Constants.HealHealPeriod`.
- `LifePetal.Wane` is the share of a full heal, with the elapsed share clamped below at `LifePetal.LeastElapsedShare`
  (0.01), the game data graph's clamp.
- In the simulation each tick heals the living member with the least health share (`PartyTargets.LeastHealth`). In a
  replay it heals the log's member.
- `LifePetal.ExtraTick` heals an extra tick of each living Life Petal at `power` of a tick, at the petal's current wane.
  `NettleToThePetal.Bind` calls it with 1.0 on `Nettlebolt.Damaged`. Symbiosis calls it with 0.25.

## Code

- `src/FellowshipSim.Core/Heroes/Sylvie/Abilities/LifePetal.cs`: `LifePetal`, `LifePetal.Sprout`,
  `LifePetal.LifespanPadSeconds`, `LifePetal.LeastElapsedShare`, `LifePetal.Wane`, `LifePetal.ExtraTick`,
  `LifePetal.HealedMember`
- `src/FellowshipSim.Core/Heroes/Sylvie/Talents/NettleToThePetal.cs`: `NettleToThePetal.Bind`
