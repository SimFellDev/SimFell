# 0385. XavianDot: Xavian's damage over time from a share of a hit

Status: Accepted

## Context

- Solar Burn's Sunburn and Sun's Touch each deal a share of a hit's damage over time, one instance on each enemy.
- Combat logs (XyGpcHjNaAzgk7mW fight 20 @ 74.748, Sunburn): 7 ticks of 593 and a partial tick of 342 over 9.02s at
  about 20% Haste. The ticks neither crit nor spread.
- Combat logs (XyGpcHjNaAzgk7mW fight 20, Sunburn refreshes 39.621-69.472): on a refresh, the old tick's share of the new
  one is 0.44-0.55, against 0.43-0.55 from the time left. The tick after a refresh is a period after the tick before it
  (tick 49.440, refresh 49.803, tick 50.538).
- Effect 2660 (Sunburn) is tagged EffectType.Dot, so its ticks run on the game's period timer.

## Decision

- `XavianDot` holds one instance per enemy. A tick deals the pool times the period over the duration, every hasted
  period, with a partial final tick for the hasted progress left, with no crit and no spread.
- `XavianDot.Apply` on an enemy that has the effect adds the damage left (the old tick times the time left over the
  period) to the new damage, restarts the duration and keeps the tick timing (`PeriodicEffect.Refresh`).
- `XavianDot.Apply` starts the ticks with `PeriodicEffect.BeginHasted`.

## Code

- `src/FellowshipSim.Core/Heroes/Xavian/Abilities/XavianDot.cs`: `XavianDot`, `XavianDot.Apply`
- `src/FellowshipSim.Core/Heroes/Xavian/Talents/SolarBurn.cs`: `SolarBurn.Bind`
