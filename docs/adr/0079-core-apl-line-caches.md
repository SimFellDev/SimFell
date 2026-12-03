# 0079. Action-list lines and names are cached by their text

Status: Accepted

## Context

An edit changes one line of an action list, and the editor parses and checks the whole list again after each edit.
Action lists look names up at every decision, and the set of names is small. A hero's abilities are fixed once the hero
is built, and each hero runs on one thread.

## Decision

- `AplDocument.ParsedLines` caches each action line's parsed action without its comment, so a long list reads the
  unchanged lines from the cache. `AplDocument.MaxParsedLines` is 20,000 lines.
- `AplListCheck.Lines` caches each hero's checked lines, so the check of a long list reads the unchanged lines from the
  cache.
- The errors and problems of an `AplLineCheck` do not name their line. The same line text is checked once, and its
  result serves every place the text appears.
- `AplNames` caches slugs and keys in `ConcurrentDictionary` instances for speed.
- `AplNames.FindAbility` caches each hero's abilities by name in a plain `Dictionary` with no lock, in a
  `ConditionalWeakTable` keyed by the hero.

## Code

- `src/FellowshipSim.Core/APL/AplDocument.cs`: `AplDocument.ParsedLines`, `AplDocument.MaxParsedLines`
- `src/FellowshipSim.Core/APL/AplListCheck.cs`: `AplListCheck.Lines`
- `src/FellowshipSim.Core/APL/AplLineCheck.cs`: `AplLineCheck`
- `src/FellowshipSim.Core/APL/AplNames.cs`: `AplNames.Slugs`, `AplNames.Keys`, `AplNames.FindAbility`
