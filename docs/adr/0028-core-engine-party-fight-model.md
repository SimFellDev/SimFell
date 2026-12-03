# 0028. A dungeon fight's party: enemies, revival and reports

Status: Accepted

## Context

A tank's or a healer's dungeon fight has a party and the pulls' enemies. No fight of the 56 whole-fight files of
`data/fights` has every member dead at one time (`tools/measure-tank-shares.cs`). The game's team respawn after a wipe
(`CRGameModeDungeon.OnTeamRespawnedAfterWipe`) is native code with no setting of its delay.

## Decision

- `PartyEnemy` health falls linearly from `MaxHealth` at `Start` to none at `DiesAt`. `HeroDamage` is the hero's damage
  to it. `BossFight` is true for an enemy of a pull with a boss in it, and for an enemy of a pull entering combat while
  a boss is in combat.
- `PartyRevival` in a healer's dungeon fight: with every member dead the pull's enemies cast nothing, and every member
  is alive at full health `PartyRevival.Seconds` after the last death. `PartyRevival.Seconds` is 8, the out-of-combat
  revive's cast `PlayerAction.Revive.CastingDuration`, and is UNVERIFIED.
- A revived hero keeps `PartyRevival.SpiritShare` (0.75) of its Spirit Points, from
  `Hero.Spirit.OnReviveSpiritPointRetainFactor` 0.75.
- `PartyDamageTakenRow` is an enemy ability (name, ID, creature) or a member (name, ID 0, no creature). `Hits`,
  `Unmitigated`, `Absorbed` and `Amount` are means per fight, and `Dtps` is the amount per second of the fights.
- `PartyDeathsReport` has the members other than the hero. `Members` lists each member that took a hit or died, with
  its deaths per fight. `FightsWithEveryMemberDead` is the share of fights (0 to 1) with every party member, the hero
  included, dead at one time.

## Code

- `src/FellowshipSim.Core/Engine/PartyEnemy.cs`: `PartyEnemy`, `PartyEnemy.HealthLost`
- `src/FellowshipSim.Core/Engine/PartyRevival.cs`: `PartyRevival.Seconds`, `PartyRevival.SpiritShare`
- `src/FellowshipSim.Core/Engine/PartyDamageTakenRow.cs`: `PartyDamageTakenRow`
- `src/FellowshipSim.Core/Engine/PartyDeathsReport.cs`: `PartyDeathsReport`
