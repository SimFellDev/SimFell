# 0202. BuildCatalog lists a hero's options from the game data and the engine

Status: Accepted

## Context

- The game data's legendary item records are 5899 Head, 5898 Chest and 5900 Legs, with the same IDs for every hero.
- A talent class with no generated half has no `Icon`. The engine knows Macabre Stratagem by its combat-log ID.
- The game data gives two of a hero's weapons one name: Rime's An'zhyr staff is a second "Void-touched Conduit".
- The engine has legendaries none of whose items the game data gives the hero.

## Decision

- `BuildCatalog.LegendarySlotOrder` lists the legendary items in the editor's order: head, chest, legs (5899, 5898,
  5900).
- A talent with no `Icon` has its icon by talent ID in `GameIcons.Talents`, else by name in `GameIcons.Names`.
- `BuildCatalog.Weapons` names a weapon by the hero's item name. A name the game data gives two of the hero's weapons is
  the engine weapon's name, else the weapon ability's name.
- `BuildCatalog.Legendaries` has one option per legendary item of the hero in the game data, each with the engine's
  legendary when the engine models one. An engine legendary none of whose items the game data gives the hero is listed by
  its first item.

## Code

- `src/FellowshipSim.UI/Build/BuildCatalog.cs`: `BuildCatalog.LegendarySlotOrder`, `BuildCatalog.Talents`,
  `BuildCatalog.Weapons`, `BuildCatalog.Legendaries`
