# 0097. Icicles of An'zhyr: waves with the cast's snapshot and a permanent curse on the game's period timer

Status: Accepted

## Context

- Icicles of An'zhyr is weapon ability 1561 (Frozen Staff of An'zhyr, weapon power 357).
- Combat logs PCaMVTFbZzNLrfx3 fight 5, 12 casts: the waves land at fixed intervals after the cast and keep the cast's
  damage, crit chance and crit power. Damage falls off beyond a target cap: every wave on 16 to 22 enemies fits one cap,
  and all 12 casts then match.
- In the same logs the first wave lands 0.27 s after the cast. The game data's `Constants.AoeVolleyDamageDelay` is 0.25.
- The curse (effect 2286) ticks on a hasted period and is permanent on the enemies hit by the final wave.
- The user stated that every re-application of the curse is a new snapshot.
- Effect 2286 is tagged `EffectType.Dot` with no tickrate exemption, a hasted period, infinite duration and no tick on
  application. The game's period timer re-arms at Period / Haste(now) at each Haste change.

## Decision

- `IciclesOfAnzhyr.FirstWaveSeconds` is 0.27. `IciclesOfAnzhyr.Execute` schedules `Constants.AoeNumberOfVolleys` waves
  from it at `Constants.AoeVolleyInterval`.
- `IciclesOfAnzhyr.Execute` takes the waves' damage, crit chance and crit power at the cast, and the curse's
  `CurseSnapshot` with them.
- `IciclesOfAnzhyr.Wave` applies the falloff sqrt(`TargetThreshold` / N) beyond `IciclesOfAnzhyr.TargetThreshold` (15).
- The final wave gives each struck enemy the cast's `CurseSnapshot`. A ticking curse keeps its timer; a new curse starts
  one.
- `IciclesOfAnzhyr.Afflict` ticks the curse on `HastedTimer.StartPeriod` at `Constants.DebuffTickInterval` while the
  enemy lives, each tick with the enemy's current snapshot.
- The constructor adds the curse's damage log ID to `Hero.DotDamageIds`.

## Code

- `src/FellowshipSim.Core/Customization/WeaponAbilities/IciclesOfAnzhyr.cs`: `IciclesOfAnzhyr.FirstWaveSeconds`,
  `IciclesOfAnzhyr.TargetThreshold`, `IciclesOfAnzhyr.Execute`, `IciclesOfAnzhyr.Wave`, `IciclesOfAnzhyr.Afflict`,
  `IciclesOfAnzhyr.CurseSnapshot`
