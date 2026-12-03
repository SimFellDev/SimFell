# 0066. Action-list text keeps older names and unread SimulationCraft arguments

Status: Accepted

## Context

Action lists written before the dungeon fight use `raid_event.<x>` and `fight_remains`. Action lists in SimulationCraft
form have arguments the engine has no use for (`line_cd=5`).

## Decision

- `AplPaths.Migrate` reads `raid_event.<x>` as `dungeon_event.<x>`, and `fight_remains` as
  `dungeon_event.fight.remains`. A list with the old names runs, and opens with the new names.
- `AplArgument` is any action argument other than `if` and `target_if` (`name=aoe`, `use_off_gcd=1`, `line_cd=5`). The
  engine reads the `ListNameKey`, `UseOffGcdKey`, `UseWhileCastingKey`, `InterruptIfKey`, `InterruptImmediateKey` and
  `TargetAllyKey` arguments and the variable arguments, and ignores every other argument.

## Code

- `src/FellowshipSim.Core/APL/AplPaths.cs`: `AplPaths.Migrate`
- `src/FellowshipSim.Core/APL/AplActionLine.cs`: `AplArgument`, `AplActionLine`
