# 0091. A gem power change in a fight moves the nodes and their stats at once

Status: Accepted

## Context

Gem power changes while the hero fights (Anomalous Residue). The overcap bonus moves with the power on every change. The
overcap effect `GE_Shared_GemOvercapBonus` raises Stamina and `PrimaryAttributeMultiplier`, both Multiplicitive, with
magnitude `GEC_Shared_GemOvercapBonus_OvercapCalculation`. Stamina raises max health (`Health.Max`).

A combatantinfo's `armor` includes Stoic's Teachings' Armor (see `Diamond.StoicsTeachingsArmorAt`), and Helena's damage
reads `Stats.Armor`.

Combat logs: d1LvbCpBWXRM8Hcm fight 14, the Xavian player with no Ruby, has maxHitPoints 51,508 before Anomalous Residue:
Ruby (effect 2706) and 54,531 at 3 stacks (Ruby 1,440: Champion's Heart - II and Titan's Blood - II).

## Decision

- `Gem.ChangePower` re-evaluates the nodes at once. The lower node of a slot comes back when the power falls. A node's
  stats change by their difference from the bound nodes', and `Gem.SwapGrant` passes a node's aura to the slot's new node.
- `Gem.ChangePower` applies the stats after every power change, with or without a node change.
- The overcap bonus in `Gem.ChangePower` reads the live power. The bound power's share is in the bound stats. The bonus
  raises Stamina as well as the Main Stat.
- `Gem.BindLater` binds the effects that follow the slot's active node (`Gem.NodeInSlot`) for a slot a live power change
  reaches first. The node's stats come through `Gem.StatEffects`.
- `Diamond.BindNode` adds Stoic's Teachings' Main Stat alone, since the build's Armor has its Armor already. A live power
  change moves the Armor through `Diamond.StatEffects`.
- `Diamond.BindNode` adds Ancient's Wisdom's aura to `Hero.PassiveAuras`. A live power change moves its Main Stat through
  `Diamond.StatEffects`, and a node's `Grants` would count the bonus twice after a swap.
- `Ruby.StatEffects` gives Stamina as a factor on the Stamina part of max health (`Domain.Health.Max`). Champion's Heart's
  factor is (S + bonus) / S, with S the Stamina without the bound node's bonus. Titan's Blood's factor is 1 + its
  increase.

## Code

- `src/FellowshipSim.Core/Customization/Gems/Gem.cs`: `Gem.ChangePower`, `Gem.SwapGrant`, `Gem.BindLater`,
  `Gem.StatEffects`
- `src/FellowshipSim.Core/Customization/Gems/Diamond.cs`: `Diamond.BindNode`, `Diamond.StatEffects`
- `src/FellowshipSim.Core/Customization/Gems/Ruby.cs`: `Ruby.StatEffects`, `Ruby.ChampionsHeartStamina`
