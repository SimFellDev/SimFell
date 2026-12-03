# 0351. Hemorrhage's tick period scaler is the product of two ordered multiplier lists

Status: Accepted

## Context

- Hemorrhage (effect 1724) ticks every `Hemorrhage.TickSeconds` / Haste times the application's tick period scaler
  (`SetByCaller.System.TickRateOverride`).
- Game data (build 26320967): a refresh replaces the spec, so the scaler reads 1, and the period timer runs on
  (`StackPeriodResetPolicy` NeverReset, `ApplyGameplayEffectSpec` exe 0x144A6A660). Each write of the scaler
  (`SetGameplayEffectCustomTickPeriodScaler` exe 0x145243620) rates the running tick again with its fraction kept (0x1452DC7E0).
- The writes come in order: the applied-to-target listeners of the application, then the applying ability's own, on the bleed
  the application returned when it is still on its enemy (`GA_Mara_BleedAttackSpender` offsets 1612, 1752 and 2209).
- Bloodrush (talent 163): `GA_Mara_BleedAttackSpender` multiplies the scaler by 1 / `Bloodrush.Constants.IncreasedTickRateWhileSingleTickRateIncrease`
  after the application (offsets 1876 to 2209) with no target count check (offsets 1658 to 1828). Ability 1517 does the same on
  each copy of a re-application (offsets 1666 to 2197). The refresh's new spec keeps the scaler from compounding. Combat logs
  (fjrCax7VzGmMZw6h fight 26, Mara player 23, the one Mara player with Bloodrush): after a refresh outside Maiden of Death the ticks
  come 0.722 to 0.739 of 3s / Haste apart (@ 51.621 on enemy 77.1), with From the Shadows' 0.87.
- Gushing Blood (talent 122), ability 1517 (`GA_Mara_Passive_Talent_ChargedResourceRefillSelfBuff_BleedAttackSpenderBleedAoe`):
  `WaitGameplayEffectAppliedToTarget` on Mara's bleed, a refresh too, gated on asset tag
  `CustomAssetTags.Mara.ChargedResourceRefillSelfBuff` (offsets 2735 to 2830). It targets enemies within radius 600 of the struck
  enemy, `PreferActorsWithoutEffect` on the bleed, closest first, at most 4, angle 270, then the struck enemy (offsets 319 to 759).
  Offset 2558 removes the struck enemy's bleed, 2629 clones the live spec (the refreshed duration), 1406 removes Mara's bleed from
  each target, 1600 applies the clone, and 1666 to 2197 write Bloodrush's multiplier on each copy. A removal by these routes has
  no partial tick (only `CheckDuration` exe 0x144A6FAB0 gives one).
- The applied-to-target listeners run the last registered first (exe 0x144A00010), and ability 1589's listener runs before
  ability 1517's. Ability 1517's clone therefore has the application's listener writes, and each copy gets them again on its own
  application. Combat logs (fjrCax7VzGmMZw6h fight 26, Mara player 23): a copy's ticks are 0.635 of 3s / Haste apart at the
  median, matching 0.87 x 0.87 / 1.2 = 0.631.
- Combat logs (fjrCax7VzGmMZw6h fight 26, Mara player 23): the 114 Hemorrhaging Strikes with a re-application are all in Maiden
  of Death, 108 on a bleed they refresh and 6 on a fresh one. Each is a removal and applications in the cast's frame, every copy
  with the struck enemy's new duration (@ 24.677: 39000ms on 77.1 and 4 others; @ 21.570: 30000ms on a fresh one), and 62 of
  them with no other enemy.
- Every enemy's bleed pays Energy at each tick, a partial one too, with Maiden of Death's multiplier: the game data reads no
  partial tick factor for the Energy, and the signal to the source ability runs in the partial tick's executions.

## Decision

- `Hemorrhage.ApplicationPeriodMultipliers` holds the listener writes of each application (From the Shadows), and
  `Hemorrhage.AbilityPeriodMultipliers` the applying ability's writes after them (Bloodrush adds 1 / 1.2 in `Bloodrush.Bind`).
- `Hemorrhage.ApplicationPeriodScaler` multiplies the scaler of 1 by the listener writes, then by the ability's writes, and
  `Hemorrhage.ApplyFromStrike` passes it to `MaraDot.Apply` at each application, a refresh included.
- `Hemorrhage.ReapplicationTargets` names the other enemies of a re-application, or null for none. `GushingBlood.Bind` sets it
  during Maiden of Death to up to `GushingBlood.Constants.AdditionalMaxTargets` active enemies besides the struck one, those
  without Mara's bleed first.
- `Hemorrhage.Reapply` takes the struck enemy's bleed off, then for each other enemy and last the struck enemy takes Mara's
  bleed off and applies a fresh copy. Each copy has the struck bleed's duration left, the scaler `ListenerPeriodScaler()` x
  `ApplicationPeriodScaler()`, and its first tick one period after it.
- `Hemorrhage.DealTick` gains `Hemorrhage.EnergyPerTick` through `Mara.GainEnergyWithMaiden` at every tick, the partial one
  included, before the damage.

## Code

- `src/FellowshipSim.Core/Heroes/Mara/Abilities/Hemorrhage.cs`: `Hemorrhage.ApplicationPeriodMultipliers`,
  `Hemorrhage.AbilityPeriodMultipliers`, `Hemorrhage.ReapplicationTargets`, `Hemorrhage.ApplyFromStrike`,
  `Hemorrhage.ApplicationPeriodScaler`, `Hemorrhage.ListenerPeriodScaler`, `Hemorrhage.Reapply`, `Hemorrhage.DealTick`
- `src/FellowshipSim.Core/Heroes/Mara/Talents/Bloodrush.cs`: `Bloodrush.Bind`
- `src/FellowshipSim.Core/Heroes/Mara/Talents/GushingBlood.cs`: `GushingBlood.Bind`
