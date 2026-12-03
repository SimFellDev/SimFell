# 0335. A Heartseeker Barrage reads Impending Heartseeker before its own Spirit Refund

Status: Accepted

## Context

- Combat log pWmcV42K39GHTLQX fight 23 @ 15.192: Impending Heartseeker from a Heartseeker Barrage cast's own Spirit Refund
  (Starstriker's Ascent) is left for the next barrage.
- Arrow k (from 0) of a barrage with Impending Heartseeker deals 1 + 0.1 x (k + 1) times a plain arrow.
- Rising Spirit raises the main stat after each Spirit Refund. Without Haste a barrage fires 10 arrows.

## Decision

- `HeartseekerBarrage.Execute` reads and removes `ImpendingHeartseeker.Buff` before `Pay`, the spend that can trigger the
  Spirit Refund.
- `HeartseekerBarrage.OnChannelTick` counts the arrow first, then multiplies by 1 +
  `Constants.ResetCooldownAndBuffAdditionalDamagePerProjectile` x the count.
- `ElarionLegendaries.Chained_Refunds_Keep_Impending_Heartseeker_Going_On_Barrages` compares the arrows of one barrage
  with its first arrow, 1 + 0.1 x (k + 1) over 1.1, and compares no barrage with another.

## Code

- `src/FellowshipSim.Core/Heroes/Elarion/Abilities/HeartseekerBarrage.cs`: `HeartseekerBarrage.Execute`,
  `HeartseekerBarrage.OnChannelTick`
- `tests/FellowshipSim.Tests/Functional/Elarion/Specific/ElarionLegendaries.cs`:
  `Chained_Refunds_Keep_Impending_Heartseeker_Going_On_Barrages`
