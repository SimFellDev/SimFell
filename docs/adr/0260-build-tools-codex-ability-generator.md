# 0260. AbilityGenerator writes a derived ability's half as differences from its base ability

Status: Accepted

## Context

An ability record with `replaces`, `subcastOf` or `triggeredBy` has a base ability, and a record listed in another
record's `additionalAbilities` belongs to that record. Several ability records of one hero can share a name.

## Decision

- `AbilityGenerator` writes the game data half of each partial class deriving from `Ability` in
  `FellowshipSim.Core.Heroes.<Hero>`. The record is the hero's ability whose Pascal case name (letters and digits only,
  apostrophe kept inside its word) is the class name, and of several records the one with a category.
- A class reaches a record with a base ability or an additional ability with `[Ability(id)]`. An ID with no record is
  CODEX046. The class derives from the base ability's class, and a missing one is CODEX047.
- A member named like a generated constant or `Constants` is CODEX009. A constant of the class's own part replaces the
  generated one, except `AbilityId`.
- `AbilityGenerator` tracks every constant name each class has, written and inherited, so a class deriving from another
  declares its own `Constants` with `new`. It also tracks the class of each record and hero.
- `AbilityGenerator.WriteClass` with a base ability's class and record writes a half deriving from the base class. The
  half has `AbilityId`, the constants whose value differs from the base ability's, and the tuning values the base
  ability has no key of with that value. A constant of the class's own half stays its own.
- Tuning keys with a field's value (`FieldTuning`) get no constant in `Constants`.

## Code

- `src/FellowshipSim.Codex.Generators/AbilityGenerator.cs`: `AbilityGenerator.WriteClass`
