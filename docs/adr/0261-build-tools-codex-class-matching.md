# 0261. The Codex generators match a hand-written class to its record by name

Status: Accepted

## Context

A generated half of a class is not in the compilation the generator reads. The generated half of a dungeon class, a
creature class and a class with `[Ability]` declares the base class, so the hand-written half names none. A talent
record's origins do not always name its hero. Item records have one line per hero, so one item ID repeats. Some
abilities are another record's additional ability or have a base ability (`replaces`, `subcastOf`, `triggeredBy`).

## Decision

- `CreatureGenerator` identifies a creature class by its name, `<Name>GameCreature`.
- `DungeonGenerator` recognises a hand-written dungeon half by its name ending in `GameDungeon` alone.
- `AbilityGenerator.DeclaredOf` returns null for a class with no `[Ability]` attribute that does not derive from
  `Ability`. A class with `[Ability]` can have no base class in its own half.
- `AbilityGenerator` matches no class by name to a record that is another record's additional ability or has a base
  ability. A class gets such a record only through `[Ability(id)]`.
- `TalentGenerator` collects the heroes of each talent from the talent-slot records.
- `TalentGenerator.PascalCase` and `WeaponGenerator.PascalCase` keep an apostrophe inside its word: Skandi's becomes
  Skandis, and Sahril's becomes Sahrils.
- `RelicPassiveGenerator` makes the granting items distinct by ID.

## Code

- `src/FellowshipSim.Codex.Generators/CreatureGenerator.cs`
- `src/FellowshipSim.Codex.Generators/DungeonGenerator.cs`
- `src/FellowshipSim.Codex.Generators/AbilityGenerator.cs`: `AbilityGenerator.DeclaredOf`
- `src/FellowshipSim.Codex.Generators/TalentGenerator.cs`: `TalentGenerator.PascalCase`
- `src/FellowshipSim.Codex.Generators/WeaponGenerator.cs`: `WeaponGenerator.PascalCase`
- `src/FellowshipSim.Codex.Generators/RelicPassiveGenerator.cs`
