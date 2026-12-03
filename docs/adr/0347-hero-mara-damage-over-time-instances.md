# 0347. Mara's damage over time effects keep one instance per enemy on the game's period timer

Status: Accepted

## Context

- Hemorrhage (effect 1724), Seething Poison (effect 1716) and Hemotoxin's poison (effect 2337) have `EffectType.Dot` in the game
  data (build 26320967), with no Haste or partial tick exemption. Their ticks run on the game's period timer.
- In the game data (build 26320967), a refresh replaces the spec (`ApplyGameplayEffectSpec` exe 0x144A6A660). The tick period
  scaler (`SetByCaller.System.TickRateOverride`) is therefore written again at each refresh, and the period timer runs on.
- An effect runs out on the server frame after its duration ends. An application in that frame is a new application, and the
  old instance's end event comes after it.
- A removal takes the effect off with no partial tick. Only a run-out gives one.

## Decision

- `MaraDot` is the base of Hemorrhage, Seething Poison and Hemotoxin's poison. It keeps one `MaraDot.Instance` per enemy, each a
  `PeriodicEffect.BeginHasted` effect with the damage log ID and the enemy.
- `MaraDot.DamageOverTime` is true for an effect tagged `EffectType.Dot`, and passes `damageOverTime` to
  `PeriodicEffect.BeginHasted`, so the ticks run on the period timer.
- `MaraDot.Instance.End` is the moment the duration runs out. The effect ends on the server frame after it.
- `MaraDot.Instance.PeriodScaler` is the tick period scaler. The unhasted period is `PeriodSeconds` times it
  (`MaraDot.BasePeriod`), and Haste shortens it.
- `MaraDot.SetPeriodScaler` keeps the tick in progress at its fraction: the time to it is the new period times the fraction
  left (`PeriodicEffect.ChangePeriod`).
- `MaraDot.Apply` on an enemy with the effect restarts the duration with up to `RefreshCarryoverFraction` of the new duration
  carried over from the time left, keeps the ticks' timing (`PeriodicEffect.Refresh`) and sets the scaler again. When
  `PeriodicEffect.Refresh` fails because the duration already ran out, the application is a new instance.
- `MaraDot.Ended` returns early when the enemy's place in `_active` holds another instance: a new application, made after this
  one's duration ran out, holds the enemy's place and its debuff. `VolatilePoison.ApplyTo`'s end handler applies the same guard
  to its `_active` entry and `VolatilePoison.Debuff`.
- `MaraDot.Expired` is raised when the effect runs out on an enemy. `MaraDot.Removed` is raised when it leaves for any reason,
  an enemy's death included.
- `MaraDot.Remove` stops the instance's effect with no partial tick.
- The poisons are not in `Hero.Abilities`, so `Mara.Initialize` constructs `Hemorrhage`, `SeethingPoison`, `VolatilePoison` and
  `CausticPoison` and registers their auras itself.

## Code

- `src/FellowshipSim.Core/Heroes/Mara/Abilities/MaraDot.cs`: `MaraDot.DamageOverTime`, `MaraDot.Expired`, `MaraDot.Removed`,
  `MaraDot.Instance.End`, `MaraDot.Instance.PeriodScaler`, `MaraDot.BasePeriod`, `MaraDot.SetPeriodScaler`, `MaraDot.Apply`,
  `MaraDot.Ended`, `MaraDot.Remove`
- `src/FellowshipSim.Core/Heroes/Mara/Abilities/VolatilePoison.cs`: `VolatilePoison.ApplyTo`
- `src/FellowshipSim.Core/Heroes/Mara/Mara.cs`: `Mara.Initialize`
