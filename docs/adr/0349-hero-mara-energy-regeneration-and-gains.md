# 0349. Mara's Energy regenerates on read, with a lost frame at a tick rate change

Status: Accepted

## Context

- Energy regenerates at `Mara.EnergyPerSecond` (15) per second x (1 + Haste), with Predator's Rush and Maiden of Death as
  multipliers (Mara `NOTES.md`, Energy).
- In the game data a change of Haste or Predator's Rush ends the regeneration timer and starts a new one after the delay until
  the next tick, with no tick at start. One frame and the old timer's remainder are lost, and a second change in that frame finds
  no watcher. Maiden of Death scales the amount with no restart.
- The size of the remainder and the order of the timer and latent ticks in a frame are not in the game data. The size is a log
  pattern: over the 8 players without Venomous Delight in the 23 Mara fights of `data/fights` (T2qLPpmMkrAtJ9B1 fight 18,
  3M2vWr8taxVfTQFY fight 53, Mara `NOTES.md`), the log's Energy falls behind the engine's by a short regeneration time at each
  Haste drop, Haste rise and Predator's Rush change.
- Mara's Spirit text (hero 11): "Increases the chance to trigger a Spirit Refund whenever you use an ability that costs Combo
  Points, causing you to refund any Energy and Combo Points spent". Combat logs (Fc8v6yWxD14GQMnV fight 19 @ 25.691): a Spirit
  Refund on a Queen's Fang gives back its Combo Points and its Energy.
- Hemorrhage's ticks and Efficient Killer gain Energy with Maiden of Death's multiplier; Widow's Bite, Venomous Delight and a
  Spirit Refund's Energy gain it without (Mara `NOTES.md`, Energy gains and Maiden of Death).

## Decision

- `Mara.RegenerateEnergy` adds the Energy regenerated since the last call at the rate then, and reads the rate again. Casts,
  spends, gains and a replay's checks call it, and so does every aura gain, removal and stack loss.
- When the tick rate (Haste and Predator's Rush, `Mara.EnergyTickRate`) changes, `Mara.RegenerateEnergy` moves
  `_energyRegeneratedAt` `Mara.EnergyLostToTimerRestartSeconds` ahead. A change during that restart adds no time to it.
- `Mara.EnergyLostToTimerRestartSeconds` is `PeriodicEffect.ServerFrameSeconds`.
- `Mara.EnergyTickSeconds` (0.1) is the period of the engine's regeneration ticks from `Mara.OnFightBegins`. The ticks let an
  action list waiting for Energy act again.
- `Mara.GainEnergyWithMaiden` multiplies a gain by `MaidenOfDeath.Constants.EnergyGainMultiplier` while Maiden of Death is on.
  Hemorrhage's ticks and Efficient Killer call it; Widow's Bite, Venomous Delight and a Spirit Refund call `Mara.GainEnergy`.
- `Mara.Initialize` sets `Hero.SpiritRefundResource` to `Mara.ComboPoints`, so a refund returns the Combo Points through the
  spend. `Mara.SpendComboPoints` records the finisher's Energy in `_lastFinisherEnergy`, and the `Hero.OnSpiritRefund` handler
  schedules a `Mara.GainEnergy` of it after `SpiritRefundDelaySeconds`.

## Consequences

- A shorter `Mara.EnergyTickSeconds` costs sim speed and changes no DPS.

## Code

- `src/FellowshipSim.Core/Heroes/Mara/Mara.cs`: `Mara.EnergyPerSecond`, `Mara.EnergyTickSeconds`,
  `Mara.EnergyLostToTimerRestartSeconds`, `Mara.RegenerateEnergy`, `Mara.EnergyTickRate`, `Mara.GainEnergyWithMaiden`,
  `Mara.OnFightBegins`, `Mara.Initialize`, `Mara.SpendComboPoints`
