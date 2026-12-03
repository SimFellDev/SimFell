# 0061. A replay takes the hero's gear reactions and other members' effects from the log

Status: Accepted

## Context

A replay has the log's events for the hero's gem and relic reactions to its hits and health, and for the absorbs and
effects on other party members. The replay deals no hit to the other members.

## Decision

- `Hero.FollowsLog` is true in a replay. The hero's gem and relic reactions to its hits and health then come from the
  log's events: the auras of Might of the Minotaur and Tranquil Resolve, the heals of Reaper's Reprieve, Unyielding
  Vitality, Rogue's Resurgence and Gilded Broach, and the absorb of Sentinel's Bastion. Their handlers do nothing, a
  revive's change of health included.
- Resonating Soul has no log event. In a replay it is a factor of each replayed hit at the replayed health, through
  `PartyMember.IncomingDamageFactors`, in place of its aura. The replayed health then changes no aura of the hero's.
- `PartyMember.IncomingDamageFactors` is raised in `SimulationContext.DealDamageTo` with
  `StatType.IncomingDamageMultiplier`. Each handler returns a factor of the hit's amount, beside the auras' multiplier.
- `PartyMember.ExternalAbsorbs` is raised in `SimulationContext.DealDamageTo` before the member's own `Absorbs`. A handler
  returns the part that absorbs outside `Absorbs` took, and the member's absorbs take their part of the rest. A replay's
  absorbs of other casters are such absorbs, because the log has each one's part of each hit.
- `Hero.ReplayReadsDifficulty` is true for a hero whose damage or heals read `EnemyTarget.Difficulty` (Vigour's
  Dawnbreaker Orb). A replay of such a hero gives each enemy the run's difficulty. Every other hero's replay script is
  unchanged.
- `Hero.TakeLoggedMemberAbsorbed` receives a replay's part of a logged hit on another party member that an absorb of the
  hero's took, with the absorb's log ID. A hero whose absorb on other members keeps state its abilities read (Aeona's
  Stagger) reads it here.
- `Hero.MemberEffectLogIds` lists the log IDs of the hero's effects on members that are neither a heal nor an absorb.
  The replay measures them against the log through `OnMemberEffect`: Aeona's staggered parts (1002739) and Stagger ticks
  (1002696). A replay script keeps the log's damage of these IDs that a member deals itself.
- `Hero.Register` lists an aura built at runtime in `RuntimeAuras`, so the replay and other tools that read every aura
  the hero can have see it. A declared `AuraDef` constant needs no call.

## Code

- `src/FellowshipSim.Core/Domain/Hero.cs`: `Hero.FollowsLog`, `Hero.ReplayReadsDifficulty`,
  `Hero.TakeLoggedMemberAbsorbed`, `Hero.MemberEffectLogIds`, `Hero.Register`
- `src/FellowshipSim.Core/Domain/PartyMember.cs`: `PartyMember.IncomingDamageFactors`, `PartyMember.ExternalAbsorbs`
