# 0137. Simc profiles hold the gear's raw stats and read older profiles as they are

Status: Accepted

## Context

A profile's stats feed `CharacterBuild`, and `CharacterBuild` holds the gear's raw stats
(`0135-core-import-character-build-raw-stats.md`).

A profile written before builds held the gear's raw stats gives the ratings as the character sheet's percentages
(`crit=30%`), and gives Main Stat and gem power with their bonuses. The sheet's percentage includes the stat enchants.

Relic and weapon lines written before builds held their gear have neither `id` nor `tempers`.

## Decision

- Profile stats are the gear's raw ones: Main Stat, Stamina and ratings as the items list them. The hero's base stats,
  stat enchants, gem nodes, sigils and relics are absent; the engine adds them. The `stat_enchants` key lists the stat
  enchants. `gems` is the sockets' and gear bonuses' gem power without Covetous Greed.
- `SimcProfile.Parse` reads an older profile as it is, each percentage as the rating that gives it, and sets
  `stats_from_old_profile=true` (`CharacterBuild.StatsFromOldProfile`). The flag marks the stats as likely wrong until
  they are edited.
- `SimcProfile.Parse` subtracts the stat enchants' rating from each rating read as a percentage.
- Lines starting with `#` are comments. The comments directly above an `actions` line belong to the action list, and so
  do the comments right after an `actions` line up to a blank line or the end of the text.
- A gear slot's line names the item, its ID and its tempers.
- In `SimcProfile.Read`, a weapon line's `id` is the hero's weapon item, the weapon is that item's, and the line's name is
  ignored. A weapon line without an `id` names the weapon by its name, which covers a weapon the engine does not model by
  its ability.
- `SimcProfile.AddWornWithTempers` adds a relic or weapon line's item as its slot's gear piece only when the line has both
  `id` and `tempers`. A relic the hero has no item of stays a relic alone.
- `source` is the FellowshipLogs link of a build read from a log (`CharacterBuild.LogSource`).

## Code

- `src/FellowshipSim.Core/Import/SimcProfile.cs`: `SimcProfile`, `SimcProfile.Parse`, `SimcProfile.Read`,
  `SimcProfile.AddWornWithTempers`
