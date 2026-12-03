# 0222. The Sim page reads a profile's setting lines by what the profile has

Status: Accepted

## Context

A sim's profile writes the incoming damage settings only off their default, and writes no `target_error` line at 0. A
profile with an `iterations` line is a sim's whole profile. Any other text, such as a pasted profile or the lines of one
card, has only some of the lines.

## Decision

- `SimPageState.UseSettings`: a profile with variance or starting Spirit switched off keeps the page's variance percent
  or starting Spirit amount and clears the on/off flag alone.
- `SimPageState.UseSettings`: a profile with an `iterations` line and no `target_error` line is a sim of every
  iteration, so `TargetError` is set to 0.
- `SimPageState.UseSettings` sets `ThreadsRestored` when the profile has a `threads` line. The browser's stored thread
  choice then no longer replaces the profile's.
- `SimPageState.UseIncomingDamageSettings`: in a profile with an `iterations` line, each missing line is its default.
  Any other text replaces the page's value for the lines it has alone.
- `SimPageState.LinesOf` returns the lines of the given keys in the profile a sim of the page runs. The party's lines
  are its members' blocks, and a party of no line is written as the `StandardParty` blocks it runs.
- `SimPageState.UseLines` puts the lines of the given keys alone in the page. A key with no line takes its default: no
  `party_member` line is the standard party, and no `incoming_hit` line is the default list. A `FormatException` names
  the line at fault.
- `SimPageState.PatternFor`: a DPS hero's sim writes no `incoming_hit` line, and the default pattern is written as null.
- `SimPageState.LoadImportedFight` puts the dungeon fight, party, damage pattern and every other setting of the fight's
  profile in the page. The build, its saved name, the action list and the tab stay, since the import's text has the
  page's own build. The dungeon's name is made a valid file name.
- `SimPageState.UseImportedFight` returns the import's problem as an error and leaves the page unchanged. It returns a
  warning for a fight of an earlier patch than `GamePatch.Current`, else none.

## Code

- `src/FellowshipSim.UI/Pages/SimPageState.cs`: `SimPageState.UseSettings`, `SimPageState.UseIncomingDamageSettings`,
  `SimPageState.LinesOf`, `SimPageState.UseLines`, `SimPageState.PatternFor`, `SimPageState.LoadImportedFight`,
  `SimPageState.UseImportedFight`
