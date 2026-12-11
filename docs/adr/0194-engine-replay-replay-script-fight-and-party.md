# 0194. Fight and party fields of the replay script

Status: Accepted

## Context

The replay script has the fight's date, dungeon modifiers and difficulty, and every player's build, from the log's
events. Balance changes apply by date. The buffs a party member gives scale with that member's augmentation ranks. Log
IDs are game IDs plus an offset: talents + 2,000,000, augmentations + 3,000,000. The log flags a cast event as an
activation for an instant cast and for a cast logged with a begincast.

## Decision

- `ReplayScript.FightDate` is the time the fight was logged, in UTC. Balance changes in force on that date apply to the
  replay.
- `ReplayScript.DungeonModifierIds` are the dungeonstart event's affixes, applied through `DungeonAffix.ApplyToHero`.
- `ReplayScript.Difficulty` is the dungeonstart event's `level` when it is an Eternal level (ADR 0388). It is set only for a hero whose damage or heals read an
  enemy's difficulty (`Hero.ReplayReadsDifficulty`), and is null and left out of the JSON for any other hero.
- `ReplayScript.Players` has every player's augmentation ranks by player ID.
- `ReplayPartyMember.WeaponTraits` are weapon-tree points keyed by log augmentation ID: 3,000,000 plus the game
  augmentation ID.
- `ReplayPartyMember.Hero` is the log's `master_data.actors[].subType`.
- `ReplayPartyMember.Stamina`, `Armor` and `MaxHealth` are the combatantinfo event's, `MaxHealth` from its `health`
  field.
- `ReplayPartyMember.Talents` are the combatantinfo's talents as game talent IDs. Each log ID there is 2,000,000 plus
  the game ID.
- `LogAura.ExtraAbilityId` is the ability the log names as the aura's cause (its `extraAbilityGameID`).
- `LogResourceSnapshot.Activation` marks the activation of an ability: a cast event the log flags as activation (an
  instant cast, or the cast logged with a begincast). The completion of a cast-time ability has it false.

## Code

- `src/FellowshipSim.Engine/Replay/ReplayScript.cs`: `ReplayScript.FightDate`, `ReplayScript.DungeonModifierIds`,
  `ReplayScript.Difficulty`, `ReplayScript.Players`, `ReplayPartyMember.WeaponTraits`, `ReplayPartyMember.Hero`,
  `ReplayPartyMember.Stamina`, `ReplayPartyMember.Armor`, `ReplayPartyMember.MaxHealth`, `ReplayPartyMember.Talents`,
  `LogAura.ExtraAbilityId`, `LogResourceSnapshot.Activation`
