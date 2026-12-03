# 0145. SimcFile splits a .simc file into an action list and a profile at the file's own offsets

Status: Accepted

## Context

The VS Code extension and the Sim page's cards check and complete a `.simc` file with two checkers: the APL Editor's for
the action list, and the engine's own parsers for the character, setting and dungeon lines. Each checker reports offsets
and line numbers, so each part has to keep the file's own positions.

## Decision

- `SimcFile` splits a `.simc` file into `ActionList` and `Profile` texts at the file's own offsets, with the other part's
  lines blanked to spaces.
- Below a hero line every line other than a comment or an action line is a profile line. With no hero line, a
  `key=value` line is a profile line and `frost_bolt,if=x` is an action.
- `SimcFile.ProfileHero` is the hero line's hero, any hero of the game. `SimcFile.Hero` is the action list's hero: the hero
  line's, or else the nearest folder of the path named after a hero (`Heroes/Rime/ActionLists`, `data/apls/Rime`). It is
  null for a hero the engine does not have.
- `SimcLanguage.Complete` takes `always`, true for a completion list the user asked for and false for one opened by typing.
- In `SimcProfileEdits.KeyList`, below a hero line an action is an action line, so of the action list's completion items
  only the action-line prefix stays. In a member's block under a `party_member` line the hero's keys are the member's keys.
- `SimcProfileEdits.Creatures` inserts a creature name quoted when it has a space or a comma, because a name with a space
  is quoted in the dungeon lines of a `.simc` file.

## Code

- `src/FellowshipSim.Engine/Simc/SimcFile.cs`: `SimcFile`, `SimcFile.Of`, `SimcFile.Hero`, `SimcFile.ProfileHero`
- `src/FellowshipSim.Engine/Simc/SimcLanguage.cs`: `SimcLanguage.Complete`
- `src/FellowshipSim.Engine/Simc/SimcProfileEdits.cs`: `SimcProfileEdits.KeyList`, `SimcProfileEdits.Creatures`
