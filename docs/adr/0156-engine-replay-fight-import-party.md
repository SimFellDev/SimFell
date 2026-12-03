# 0156. A fight import reads a whole-fight file's party

Status: Accepted

## Context

- The pattern lines act in a sim with incoming damage, a tank's or a healer's. They read the party's hits taken. A
  player's slice of a fight lacks them.
- Four whole-fight files (b649dhNptyW132Tm fight 5, GXFz3pZ94aQr2chV fight 3, P1yMmDGAWhnHNXTQ fight 16,
  qrdKLXWa4yR81gHk fight 2) have a fifth `friendlyPlayers` entry with hero Unknown and no `combatantinfo`.
- 2FWA9pVC1MjLKTzv fight 3 has Faeyurae the Mara in `friendlyPlayers` with no `combatantinfo` and 228 hits taken.

## Decision

- `FightImport.Run` requires a whole-fight file for a tank or healer hero. The dungeon and party read the same from a
  whole fight.
- `FightParty` members are the players of `friendlyPlayers` with a `combatantinfo` event, or with a hero of a hero record
  (`GameHeroData.ByName`) and no `combatantinfo`. The Unknown entries are no member. Faeyurae is a member with health from
  those hits (`FightPartyMember.HasCombatantInfo` false).
- `FightPartyMember` takes its hero from `master_data.actors[].subType`. Its totals (max health, Armor, Stamina, ratings,
  primary stat as the highest of strength, agility and intellect, with gear, gems and talents counted in) are the
  player's `combatantinfo` event's. A player with no `combatantinfo` has the highest `maxHitPoints` of its
  `targetResources` as max health, and 0 for Armor, Stamina, ratings and primary stat.

## Code

- `src/FellowshipSim.Engine/Replay/FightImport.cs`: `FightImport.Run`, `FightImport.OnePlayersEventsProblem`
- `src/FellowshipSim.Engine/Replay/FightParty.cs`: `FightParty`
- `src/FellowshipSim.Engine/Replay/FightPartyMember.cs`: `FightPartyMember.HasCombatantInfo`
