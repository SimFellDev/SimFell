# 0266. Tuning constant names come from the key's segments after the hero rule

Status: Accepted

## Context

Internal hero names in tuning keys differ from hero names: `Firemage` is Ardeos, and `Gunde` is both segment and name.
Each hero's portrait name has the internal name as an underscore-separated part (`hero_portrait_Firemage_default`). A
field of kind `ConstantsRow` in a record's `fieldSources` has the value of its one row.

## Decision

- `TuningEntry` has `Key` (the tuning key) and `NameKey` (the key the constant name is built from): the key itself, or
  for a rank run the key without `Trait.<Row>.`. `ByRank` marks an array of rank values.
- `TuningNames` builds a constant name in a record's nested `Constants` by joining the tuning key's segments in Pascal
  case (`EnergyGainProc.AgilityCoefficient` is `EnergyGainProcAgilityCoefficient`) after the hero rule: a first segment
  naming the record's own hero is dropped, and one naming another hero becomes that hero's name. A value by rank has
  `ByRank` after its name.
- `HeroSegment` pairs a first segment naming a hero with the hero's name.
- `HeroSegments` yields each hero's name plus internal names (`Firemage`, `Bowguy`, `Warmaster`): first segments equal in
  any case to a part of exactly one hero's portrait. An internal name's hero is the hero whose records (their heroes and
  hero origins) have the most tuning keys starting with it. A segment whose portrait-part hero differs from that hero
  names no hero.
- `TuningNames.Groups` puts two keys of one record with one value and one last segment in one constant when the
  segments of one, after the hero rule, end with the segments of the other (`Duration` and `Talent.Buff.Duration`). The
  constant has the shortest key's name (by length, then ordinal). A key whose segments end two keys, of which neither
  ends the other, is in no group with them: `Duration` beside `Buff.Duration` and `Debuff.Duration` gives three
  constants.
- `TuningNames.Of` returns the constants in the order of the game data. It reports two keys with one name and different
  values as `SharedName` (CODEX038), and the constant keeps the first key's value. A hand-written constant or static
  readonly field with the name of a `Constants` member is CODEX039.
- `FieldTuning`: the keys in a `ConstantsRow` field's tuning member are that row in the record's tuning. The field's
  constant is that value, so those keys get no constant in `Constants`. A key with a value by rank keeps its constant,
  since the field has the first rank alone.
- `WeaponGenerator` merges a tuning key of the power into the granted ability's field when the field and the key have one
  row. The key then gets no `Constants` entry (`FieldTuning.KeysOf`).

## Code

- `src/FellowshipSim.Codex.Generators/TuningEntry.cs`: `TuningEntry`
- `src/FellowshipSim.Codex.Generators/TuningNames.cs`: `TuningNames.Of`, `TuningNames.Groups`
- `src/FellowshipSim.Codex.Generators/HeroSegment.cs`: `HeroSegment`
- `src/FellowshipSim.Codex.Generators/HeroSegments.cs`: `HeroSegments`
- `src/FellowshipSim.Codex.Generators/FieldTuning.cs`: `FieldTuning.KeysOf`
- `src/FellowshipSim.Codex.Generators/WeaponGenerator.cs`
