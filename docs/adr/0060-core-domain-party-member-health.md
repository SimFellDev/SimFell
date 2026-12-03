# 0060. A party member's health changes at events alone

Status: Accepted

## Context

A log's `heal` event has `amount` and `overheal`. A replay follows the log's health and the log's deaths. The action
lists' `incoming_damage_<n>s` reads the health a member lost to enemy hits in the last n seconds.

## Decision

- `Health` changes at events alone, through `Health.Lose` and `Health.Restore`. A loss to 0 kills the member, unless a
  `PartyMember.BeforeDeath` handler keeps it at 1. In a fight with no deaths (`SimulationContext.Deaths` false) health
  stops at 1. In a tank's sim (`SimulationContext.ExternalHealing`) such a loss of the hero counts as a death of the fight
  with no death of the member: the member's health is full again. A dead member loses and restores nothing until
  `SimulationContext.Revive`.
- `Health.Max` is the actor's `StatBlock.MaxHealth` with the Stamina modifiers of the actor's auras
  (`StatBlock.MaxHealthWithStamina`; the live gem power overcap, `Gem.ChangePower`), then with their `StatType.MaxHealth`
  modifiers.
- `Health.Set` is for a replay following a log's health. The living member's health is the value clamped from 1 to
  `Health.Max`. A change raises `Hero.OnHealthChanged` for the hero's member. A dead member keeps 0.
- `Health.Kill` kills the member at any health, for a death the log has.
- `HealingDone.Amount` plus `HealingDone.Overheal` is the heal before the member's missing health limits it, to match
  the log's `heal` event.
- `DamageTakenHistory` has the health a member lost to each enemy hit (`DamageTaken.Amount`) in time order, for
  `incoming_damage_<n>s`. A hit is in the last n seconds from its time until n seconds after it. Its arrays grow by
  doubling, so a hit adds no allocation of its own, and a fight with no hit allocates nothing.

## Code

- `src/FellowshipSim.Core/Domain/Health.cs`: `Health.Lose`, `Health.Restore`, `Health.Max`, `Health.Set`, `Health.Kill`
- `src/FellowshipSim.Core/Domain/HealingDone.cs`: `HealingDone.Raw`
- `src/FellowshipSim.Core/Domain/DamageTakenHistory.cs`: `DamageTakenHistory.Add`, `DamageTakenHistory.Taken`, `DamageTakenHistory.Leaves`
- `src/FellowshipSim.Core/Engine/SimulationContext.cs`: `SimulationContext.Deaths`, `SimulationContext.ExternalHealing`, `SimulationContext.Revive`
