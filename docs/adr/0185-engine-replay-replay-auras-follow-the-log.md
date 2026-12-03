# 0185. A replay gives the hero the auras the engine does not simulate at the log's events

Status: Accepted

## Context

- Situational auras (`Hero.SituationalAuras`) depend on what the engine does not simulate.
- Might of the Minotaur drops only below a health threshold, and the log's starting Main Stat includes it.
- A gem power change in the fight (Anomalous Residue) gives a gem the rank the hero was not built with, and the log
  shows that rank.
- A refresh logs no stacks. Gunde's Owed in Blood refreshes at its maximum.
- Tranquil Resolve (Diamond, both ranks): a gain comes with the hit of its server tick and leaves it unreduced. The
  removal comes after the hits of its own tick, which it reduces. Combat logs, 26 Sylvie slices of patch 0.5.1.0: 86
  gains in 9 slices. T2qLPpmMkrAtJ9B1 fight 18: 1928 at 378.588 with a Calamity Rift tick mitigated 968 of 14,739, the
  next at 381.593 mitigated 6,894 of 14,711; 1928 at 399.594, removed at 405.605 with the tick of that millisecond
  mitigated 8,995 of 18,393. TV8Bqb42jdLnF1JY fight 5: 1927 from 354.526 to 360.538, with a tick at 360.537 under it.
  ZLF23DY8jh4Xb6mC fight 10: 1927 at 988.579 with its Arcane Volley hit logged at 988.580. Anomalous Residue gives
  Diamond 1002708.
- The replay deals a logged hit after the engine's events up to its time.
- The replay deals the other party members no hit.
- An aura whose first event in the log is its removal carried over from an earlier pull, and its time left at the start
  is unknown. Combat logs: The Wayfarer's cooldown, effect 3183, runs out in N18KtgP3rvpYGm24 fight 27 and
  Rzg1nQNHpm2fhYtB fights 23 and 24 with no application before. mThk4v1f8WGbBd7Q fight 1: Natural Selection's first
  event on every member is a removal at the Sylvie's death.
- The log's state of an aura ID shown from several sources on the player merges them (another player's Inspired
  Allegiance and the hero's own). The log then says nothing certain about the hero's own aura.
- The pre-cast check matches auras within tolerance after the step, and a cast that toggles an aura gains it in the log.
  Log cases: a mount's end of Stealth (WcTBrQNX46m9axqP fight 7 @ 517.728 before Brooding Shadows @ 533.934, Seething
  Poison hits behind it; p8VJDcBdxa7ghqG3 fight 124 @ 509.279; pWmcV42K39GHTLQX fight 23 @ 1566.089).

## Decision

- `ApplyExternalAura`: external auras other actors put on the player or on enemies take their effect from the
  `PartyBuffs` catalogue, and the log decides when they end. Auras the catalogue does not list are reported.
- Anomalous Residue on the player: the log's stacks set the colour's gem power through `AnomalousOrbs.SetResidue`, and a
  refresh keeps the stacks (`ChangeResidue`).
- `ExternalAuraDef` builds the aura from the `PartyBuffs` catalogue with one instance per source, so the same buff from
  two players stacks. The aura lasts until the log removes it, and is scaled to the source player's rank when it comes
  from one of their sigils. It is null for buffs the catalogue does not list.
- `FollowSituationalAuras` gives the hero each situational aura exactly when the log does. One whose first logged event
  is a loss was up as the fight began. One on the Main Stat with no logged event was up the whole fight. A gem's
  situational nodes are followed at both ranks, the rank the hero was not built with included.
- A refresh keeps the stacks the aura has.
- `FollowTranquilResolve` puts Tranquil Resolve on the hero at the log's events of it, held from a gain to the log's
  removal. Each event comes after the hits of its server tick, `ReplayOptions.SameTickSeconds` later. The gem's reaction
  to a Magic hit taken is the log's (`Hero.FollowsLog`).
- `FollowMemberAuras` applies and removes the hero's auras on party members (`Hero.MemberAuras`) on each member, the
  hero's member included, at the log's events of that aura from the hero. The hero's abilities apply none of them
  (`Hero.ApplyMemberAura`). One whose first event on a member is its removal was on it as the fight began.
- `FollowMemberAbsorbed` gives the hero the parts of the logged hits on other party members that the hero's absorbs took
  (`Hero.TakeLoggedMemberAbsorbed`) at their time.
- `CarryOverAuras` gives a modeled aura whose first event on the player is its removal to the hero from the start until
  the log removes it. Nothing the engine does moves that end.
- `CarryOverExternalAuras` gives the hero another player's aura whose first logged event is its removal from the start,
  as its `PartyBuffs` aura, and the log's removal ends it.
- `SyncToLog` skips the aura IDs the log shows from several sources on the player (`_sharedAuraIds`).
- `SyncToLog` ends an aura the engine still holds (`Ability.RecastEnds`) when the log shows it gained after absence on
  that cast.

## Code

- `src/FellowshipSim.Engine/Replay/ReplayDriver.cs`: `ReplayDriver.ApplyExternalAura`, `ReplayDriver.ChangeResidue`,
  `ReplayDriver.ExternalAuraDef`, `ReplayDriver.FollowSituationalAuras`, `ReplayDriver.FollowTranquilResolve`,
  `ReplayDriver.FollowMemberAuras`, `ReplayDriver.FollowMemberAbsorbed`, `ReplayDriver.CarryOverAuras`,
  `ReplayDriver.CarryOverExternalAuras`, `ReplayDriver.SyncToLog`
