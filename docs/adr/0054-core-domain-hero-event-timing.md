# 0054. Each hero and party member event has a fixed moment and payload

Status: Accepted

## Context

Talents, gear and the replay subscribe to the events of `Hero` and `PartyMember`. A handler's result depends on the state
at the moment of the event and on which cases raise it.

## Decision

- `Hero.OnChannelTick` is raised after the ability's own tick effects. Its double is the tick's fraction, below 1 for a
  partial tick.
- `Hero.OnResourceGained` passes the amount added and the enemy it came from, if any (Anima from a Frost Bolt's target).
  A Spirit Refund raises no `OnResourceGained`, because it gives back what was spent.
- `Hero.OnEnemyDefeated` is raised for an enemy in combat that was defeated, as it is removed. An enemy that left combat
  alive raises nothing.
- `Hero.OnHealingDone` is raised from `SimulationContext.ApplyHeal` with the heal result, its ability (null for a heal of
  no ability) and the healed member. A heal on a dead member raises nothing.
- `Hero.CastMember` is the party member of the cast whose hook runs now. It is set inside `OnCastStarted`,
  `OnCastCompleted`, `OnCastCancelled`, `OnChannelTick`, `OnChannelEnded` and the cast's own resolve
  (`CastBonus.Member`). It is null outside them and for an ability with no party member target.
- `Hero.PrepareCast` sets `CastBonus.Member` from `CastMember` only when `source` is null. A free cast of a proc has no
  member of its own, and the ability's target rule picks one.
- `Hero.FightBegun` is raised at the end of `BeginFight` with the fight's `SimulationContext`. Gear binds its handlers on
  the fight's party members there and starts its whole-fight work on the fight's clock, because the hero outlives each
  fight's `SimulationContext`.
- `PartyMember.DamageTaken` is raised as an enemy's hit on the member has its result (`SimulationContext.DealDamageTo`),
  after the member's health has lost its amount.
- `PartyMember.Died` is raised as the member dies, after its cast, channel and auras have ended.

## Code

- `src/FellowshipSim.Core/Domain/Hero.cs`: `Hero.OnChannelTick`, `Hero.OnResourceGained`, `Hero.OnEnemyDefeated`,
  `Hero.OnHealingDone`, `Hero.CastMember`, `Hero.PrepareCast`, `Hero.FightBegun`
- `src/FellowshipSim.Core/Domain/PartyMember.cs`: `PartyMember.DamageTaken`, `PartyMember.Died`
