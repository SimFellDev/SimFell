# 0083. Al'zerac's Shackle: Freeze, explosion and Slow from the combat logs

Status: Accepted

## Context

- Al'zerac's Shackle is weapon ability 152 (weapon power 348), cooldown 30 s, castable during the global cooldown. The
  explosion (coefficient 0.63) falls off as sqrt(8/N) beyond 8 enemies (game data `targetCountFalloff`).
- Combat logs 1cAfr4DvZKzMqV76 fight 10 and five other Xavian fights:
  - Freeze (effect 63) lands 0.135 to 0.202 s after the cast, 4 to 6 server frames and mostly 5. It lasts 3.007 s and
    ticks every 1.5 s shortened by Haste, with a partial final tick.
  - The explosion is logged as 152 on every enemy, the frozen one included, as Freeze ends.
  - Slow (effect 65, "Al'zerac's Shackle: Slow") lasts 15 s, the effect record's duration in game data. The tooltip's 12
    seconds is wrong. Slow ticks every 2 s shortened by Haste, with a partial final tick. A new explosion on a slowed
    enemy restarts the duration and the tick period with no tick at the refresh: over 36 refreshes the next tick comes
    one period after the refresh.
- Freeze and Slow ticks have the weapon ability's crit chance bonus (Brave Machinations). Over 19 Xavian fights, Shackle
  hits crit 79 to 96% at Brave Machinations rank 4, 55 to 63% at rank 1, and 31% without it.
- Slow ticks hold their size when a damage buff changes during the Slow. Meiko's Twin Souls: Army of One (+20%) falling
  gives 1.005 of the earlier ticks over 196 Slows, and rising gives 0.993 over 73 Slows. Helena's Martial Initiative
  falling gives 0.992 over 2,490 Slows.
- UNVERIFIED: Freeze's numbers taken at application. Meiko's Freezes with Army of One changing give 1.051 of the earlier
  ticks falling over 2 Freezes and 0.994 rising over 3 Freezes. Crit chance taken at application is also UNVERIFIED.
- Effects 63 and 65 have no RemoveOnDeath tag. Over every tank fight, 23,007 of 208,854 Slow ticks and 117 of 8,722
  Freeze ticks hit an enemy after its logged death.
- An enemy that dies frozen gives no explosion: 60 of 74 such Freezes. In the other 14 the enemy died in the server frame
  of the explosion.
- Effects 63 and 65 are tagged `EffectType.Dot`.

## Decision

- `AlzeracsShackle.FreezeLandSeconds` is 0.168. `AlzeracsShackle.Execute` schedules the Freeze that long after the cast.
- `AlzeracsShackle.SlowSeconds` is 15.0.
- `AlzeracsShackle.Explode` hits every active enemy with the falloff sqrt(`TargetThreshold` / N) beyond
  `AlzeracsShackle.TargetThreshold` (8), and applies Slow to each.
- `AlzeracsShackle.Chill` stops a running Slow on the enemy and starts a new one, with no tick on start.
- Freeze and Slow run on `PeriodicEffect.BeginHasted` with `partialFinalTick: true` and `TicksAfterTargetDies`.
- `AlzeracsShackle.Tick.Take` takes damage, crit chance with the weapon ability's `CritChanceBonus`, and crit power at
  application. `AlzeracsShackle.Tick.Deal` applies the enemy's multipliers at each tick.
- A Freeze ended on a dead enemy gives no explosion.
- The constructor adds the Freeze and Slow tick damage log IDs to `Hero.DotDamageIds`.

## Code

- `src/FellowshipSim.Core/Customization/WeaponAbilities/AlzeracsShackle.cs`: `AlzeracsShackle.FreezeLandSeconds`,
  `AlzeracsShackle.SlowSeconds`, `AlzeracsShackle.TargetThreshold`, `AlzeracsShackle.Execute`, `AlzeracsShackle.Frost`,
  `AlzeracsShackle.Explode`, `AlzeracsShackle.Chill`, `AlzeracsShackle.Tick`
