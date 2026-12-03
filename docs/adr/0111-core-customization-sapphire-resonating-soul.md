# 0111. Resonating Soul reduces the damage the hero takes by steps of missing health

Status: Accepted

## Context

Resonating Soul's effect is `GE_GemBonus_IncomingHealMultiplierForMissingHealth_IncHealBuff`, effect 1929:
IncomingDamageMultiplier MultiplyCompound with its value set at runtime. The export's record has no magnitude. The effect
changes the damage the hero takes alone, against what its name says (combat logs: kYCNMwGW6cRKngr2 fight 2 and
1p7AXmHfwV9CYMxR fight 30, 61 hits; WP03).

The reduction per point of missing health is `CT_GemConstants` row
`GemBonus.IncomingHealMultiplierForMissingHealth.MultiplierPerMissingHealthPercentage.Small` (0.001) for node 3 (rank I)
and row `GemBonus.IncomingHealMultiplierForMissingHealth.MultiplierPerMissingHealthPercentage.Medium` (0.003) for node 8
(rank II). The step is 10 points of missing health: "For every 10% Health you are missing", node value `HealthInterval`
0.1. The record's own values are the node's DamageReduction, 0.01 and 0.03 a step. These equal the step times the rows.

The steps are floor(round(100 x missing share) / 10), with no cap. Source: Blueprint
`GA_GemBonus_IncomingHealMultiplierForMissingHealth_Base`, ubergraph offsets 1414 to 1933 and 329 to 1239; WP03's research,
`data/research/tank-healer/wp03/gda3`. The Blueprint recomputes the effect on every Health change. No log has the aura's
events. An aura's change moves the order of the hero's events at one time.

## Decision

- `Sapphire.ResonatingSoulEffectId` (1929), `Sapphire.ResonatingSoulSmallPerPercent` (0.001),
  `Sapphire.ResonatingSoulMediumPerPercent` (0.003) and `Sapphire.ResonatingSoulStepPercent` (10) hold the values above.
- `Sapphire.ResonatingSoulSteps` is floor(round(100 x missing share) / 10).
- `Sapphire.ResonatingSoulAura` is IncomingDamageMultiplier x (1 - step percent x steps x the row's per-percent value),
  and null at zero steps.
- `Sapphire.BindResonatingSoul` recomputes the active rank's aura at every health change, replacing the old step's aura
  and removing it at zero steps.
- In a replay (`Hero.FollowsLog`) the hero has no Resonating Soul aura. Each hit on the hero has the multiplier of its
  health then as a factor of the hero's member (`PartyMember.IncomingDamageFactors`), so the hero's auras stay the same
  at each replayed hit and heal.

## Code

- `src/FellowshipSim.Core/Customization/Gems/Sapphire.cs`: `Sapphire.ResonatingSoulEffectId`,
  `Sapphire.ResonatingSoulSmallPerPercent`, `Sapphire.ResonatingSoulMediumPerPercent`,
  `Sapphire.ResonatingSoulStepPercent`, `Sapphire.ResonatingSoulSteps`, `Sapphire.ResonatingSoulAura`,
  `Sapphire.ResonatingSoulMultiplier`, `Sapphire.BindResonatingSoul`, `Sapphire.ReplayFactor`
