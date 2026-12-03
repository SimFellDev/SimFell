# 0380. Soulbrand's brands: the Grand Design's enemies and a branded enemy's death

Status: Accepted

## Context

A Grand Design of Soulbrand brands up to 4 enemies. In combat logs, the enemies of a cast are the enemies of the cast's
Remnant hits (effect 2432, logged as 1002432).

Ruptured Soul reads the ticks a brand has left when its enemy dies. The brand ticks every 3 s over Haste, with a partial last
tick.

## Decision

- `Soulbrand.Execute` passes the cast's target and, for a Grand Design with more than one enemy in combat, every active
  enemy to `IOutcomeSource.SelectTargets` under `Soulbrand.RemnantLogId`. An exact replay therefore brands the enemies of the
  log's Remnant hits of the cast. The Grand Design takes the first `RuneAbility.GrandDesignTargets` of the enemies the
  outcome source keeps, so free dice fills its slots with the enemies the player was fighting.
- At a branded enemy's death, `Soulbrand.SameFight` counts the ticks left to the brand's nominal end (`End` less
  `AuraContainer.ExpiryLagSeconds`) at the hasted period now, with the partial last tick as its share, and raises
  `Soulbrand.BrandedEnemyDied` with them.

## Code

- `src/FellowshipSim.Core/Heroes/Vigour/Abilities/Soulbrand.cs`: `Soulbrand.Execute`, `Soulbrand.SameFight`,
  `Soulbrand.BrandedEnemyDied`
