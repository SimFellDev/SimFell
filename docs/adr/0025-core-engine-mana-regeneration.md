# 0025. ManaRegeneration ticks on whole server frames

Status: Accepted

## Context

- A hero record's base attributes `ManaRegenRate`, `ManaRegenTickTime`, `OutOfCombatManaRegenRate` and
  `OutOfCombatManaRegenTickTime` set passive Mana regeneration. In combat means an enemy in combat.
- Effects 2277 (the healers' Spirit of Heroism, "Mana regeneration is increased by 600%") and 2662 apply ManaRegenRate
  MultiplyCompound 3 and ManaRegenTickTime MultiplyCompound 0.5.
- The game's regeneration is a one-shot FTimerManager timer set again in its own callback (hero tick 0x1453096E0, set at
  0x145309838 to 0x145309905). It reads the tick time as it is set. A timer fires in the first frame past its expiry, and
  the rest of that frame is dropped (FTimerManager::Tick 0x144057ED0), at NetServerMaxTickRate=30 (BaseEngine.ini;
  game-data-binary, build 26320967).
- Combat logs, 26 Sylvie slices of patch 0.5.1.0: out of Spirit of Heroism her Mana rises 0.72 every 0.1 s (3 frames).
  Under it her Mana rises 2.16 every 2 frames (0.067 s for a tick time of 0.05 s), about 32.4 a second.
  kYCNMwGW6cRKngr2 fight 2: 762.45 at 118.376 to 797.01 at 119.412, 16 ticks in 1.036 s. mThk4v1f8WGbBd7Q fight 1: 72.54
  at 117.080 to 156.78 at 119.655, 39 ticks in 2.575 s.

## Decision

- `ManaRegeneration.PerTick` is max Mana x `Rate` in combat or x `OutOfCombatRate` out of combat, times each of
  `Multipliers`, times `SpiritOfHeroismRateMultiplier` while the hero has Spirit of Heroism.
- `ManaRegeneration.SpiritOfHeroismRateMultiplier` is 3.0 and `ManaRegeneration.SpiritOfHeroismTickTimeMultiplier` is 0.5.
- `ManaRegeneration.TickPeriod` is the tick time, times `SpiritOfHeroismTickTimeMultiplier` under Spirit of Heroism,
  rounded up to whole server frames (`PeriodicEffect.ServerFrameSeconds`).
- `ManaRegeneration.Start` schedules each tick again from the tick, with the tick period read at that tick.

## Code

- `src/FellowshipSim.Core/Engine/ManaRegeneration.cs`: `ManaRegeneration.PerTick`, `ManaRegeneration.TickPeriod`,
  `ManaRegeneration.Start`, `ManaRegeneration.SpiritOfHeroismRateMultiplier`,
  `ManaRegeneration.SpiritOfHeroismTickTimeMultiplier`
