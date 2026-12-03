# 0209. The dungeon editor: pulls, groups, import and saved dungeons

Status: Accepted

## Context

A dungeon fight's pulls are built as actions of the action-list editor. A saved dungeon's name is a file name. A tank's
or a healer's Sim page with incoming damage imports a fight's log link on the Damage pattern card. Some WebViews lack
CSS `field-sizing` support.

## Decision

- `DungeonCard.LogLink` is false where a fight's log link imports on the Damage pattern card. The import dialog then
  takes a dungeon profile alone. `FightCards.DungeonLogLink` passes it on.
- When opening a saved dungeon fails, `DungeonCard` keeps the editor's current dungeon and keeps the picker on the
  dungeon that did not open, so the user can delete it.
- An imported dungeon's name goes through `ActionListStore.ValidName`, because a saved dungeon's name is used as a file
  name.
- `EnemyGroupBox.PullSeconds` is the duration of the group's pull in seconds. The group's enemies die at that time
  unless the group has its own time (`DiesSeconds`).
- `EnemyGroupBox.CanDelete` is false for a pull's only group, so a pull always keeps at least one group.
- `PullItem.NewTrash` is the trash group of a new pull and the one the + Enemy group button adds: five Coldbrine Fiends,
  with their game data health and Spirit Points. `PullItem.NewBoss` is the boss of a new boss pull and the one the +
  Boss button adds: Ancient Koros, with its game data health and Spirit Points.
- `PullItem` counts drag enters and leaves of the item and its children in `_entered`, because child elements fire
  their own `dragenter` and `dragleave`. The item is under the drag while more enters than leaves have happened.
- `PullItem`'s styles follow the action-list editor's action rows (`Apl/ActionItem`, `Apl/ActionDetail`), because a
  pull is built as an action of that editor.
- The comment textareas of `DungeonCard`, `EnemyGroupBox` and `PullItem` use `field-sizing: content` to be as tall as
  their wrapped lines. A WebView without `field-sizing` support shows one row per line.

## Code

- `src/FellowshipSim.UI/Pages/DungeonCard.razor`: `DungeonCard.LogLink`, the saved dungeon open handler, the log import
  handler
- `src/FellowshipSim.UI/Pages/FightCards.razor`: `FightCards.DungeonLogLink`
- `src/FellowshipSim.UI/Pages/EnemyGroupBox.razor`: `EnemyGroupBox.PullSeconds`, `EnemyGroupBox.CanDelete`
- `src/FellowshipSim.UI/Pages/PullItem.razor`: `PullItem.NewTrash`, `PullItem.NewBoss`, `PullItem._entered`
- `src/FellowshipSim.UI/Pages/PullItem.razor.css`: `textarea.comment`
- `src/FellowshipSim.UI/Pages/DungeonCard.razor.css`, `src/FellowshipSim.UI/Pages/EnemyGroupBox.razor.css`: the
  comment textarea
