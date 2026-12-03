# 0053. In a healer's sim the other members take damage through measured terms

Status: Accepted

## Context

In a sim of a hero with role `Role.Healer`, every party member takes damage, and the hero alone casts. The heals and
absorbs of the other players, a tank member's mitigation and a tank's effects on its allies come from the whole-fight
files in data/fights.

Helena's effects on the other players come from the tank players of the fights of `TankMemberShares`
(data/research/tank-healer/healer-sim-deaths/tank-auras.txt). Across her 20 fights:

- 0.3751 of the other players' 193.8 M unmitigated enemy damage falls under Martial Command's party buff (effect 1240,
  log ID 1001240). Single fights: D1fBhVPkwYKXWbpr fight 1 0.153, xkGbdm8aNDwTcgjF fight 17 0.341, WcTBrQNX46m9axqP
  fight 12 0.463.
- 0.0563 of the same damage falls under Grand Melee's friendly aura (effect 2205, log ID 1002205). Single fights:
  8vb2pTAhFQRcktaD fight 2 0.087, D1fBhVPkwYKXWbpr fight 1 0.025.

## Decision

- `PartyMember.TakesDamage` is true for the hero, and for every member in a sim of a hero with role `Role.Healer`. An
  enemy's target rule picks among every member, and a hit goes to a member with `TakesDamage` true.
- `PartyMember.Sustain` is the share of a hit the member leaves to the hero after the heals and absorbs of the players
  with no cast in the sim (`PartyMemberSpec.Sustain`), in a sim where the member takes damage. It is 1 for the hero and
  every other member.
- `PartyMember.OwnDamageTaken` is the share of the damage-taken formula's damage that a member other than the hero takes
  for its own mitigation and healing (`PartyMemberSpec.OwnDamageTaken`), in a sim where it takes damage. It is 1 for the
  hero and every other member.
- `PartyMemberSpec`: a member with role `Role.Tank` and `DamageTaken` takes each enemy hit as its raw amount times the
  share of the hit's class (`SimulationContext.DealDamageTo`). With `DamageTaken` null it takes each hit through the
  damage-taken formula. `OwnDamageTaken` is `DpsMemberDamageTaken` for a DPS member of a party line, 1 for none.
  `PrimaryStat` and the ratings are the member's totals as its character sheet shows them, every bonus of its gear, gems
  and talents counted in; 0 for none.
- `PartyMember.AllyEffects` holds a tank member's effects on the other members while it lives
  (`TankMemberEffects.For`): only for a member other than the hero with role `Role.Tank` that takes damage. It is null for
  every other member and for a tank hero with no effects.
- `TankMemberEffect`: the member casts nothing, so each effect is the share of the logs' allies its hero's casts reach.
  `AllyDamageTaken` multiplies each enemy hit on a member with no tank shares, the hero among them, and
  `AllyMagicDamageTaken` multiplies a magic hit besides it. A dead member has none of them.
- `TankMemberEffects.For` gives Helena `AllyDamageTaken` and `AllyMagicDamageTaken` of
  `MeanMultiplier(multiplier, share)` = 1 - (1 - the aura's multiplier) x share, with `HelenaMartialCommandShare` 0.3751
  and `HelenaGrandMeleeShare` 0.0563. Meiko's and Xavian's effects are 1.

## Code

- `src/FellowshipSim.Core/Domain/PartyMember.cs`: `PartyMember.TakesDamage`, `PartyMember.Sustain`,
  `PartyMember.OwnDamageTaken`, `PartyMember.AllyEffects`
- `src/FellowshipSim.Core/Domain/PartyMemberSpec.cs`: `PartyMemberSpec`
- `src/FellowshipSim.Core/Domain/TankMemberEffect.cs`: `TankMemberEffect`
- `src/FellowshipSim.Core/Domain/TankMemberEffects.cs`: `TankMemberEffects.For`, `TankMemberEffects.MeanMultiplier`,
  `TankMemberEffects.HelenaMartialCommandShare`, `TankMemberEffects.HelenaGrandMeleeShare`
