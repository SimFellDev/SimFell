# 0394. A character profile sims with the engine's defaults: incoming damage on, the hero's Default action list

Status: Accepted

## Context

- Each hero has a built-in action list named `Default` (`DefaultActionLists`), and the engine has a built-in dungeon named
  `Default` (`DefaultDungeons`). `simfell --dungeon Default` adds that dungeon's lines to each profile.
- A tank's or a healer's HPS and DTPS come from incoming damage. A DPS hero's fight has no incoming damage.
- The report profiles of `profiles/<patch>/` (ADR 0386) are one hero's gear and talents each, and every file of a folder
  sims the same dungeon and its hero's `Default` action list.

## Decision

- **Incoming damage.** `incoming_damage` is `true` without a line (`SimProfile.Parse`, and `SimSettings.IncomingDamage`'s
  default), and `incoming_damage=false` turns it off. `SimSettings.IncomingDamageFor` is the setting for the hero's role: on for a tank or a healer with the setting on,
  and off for a DPS hero, whose line is no problem. `SimSettings.FightFor` builds the fight options and the standard
  party with it, so a DPS hero's fight has no damage pattern and no standard party. `SimProfile.Format` writes
  `incoming_damage=false` alone, and `SettingKeys` has the key when the setting is off. The Sim page's
  `SimPageState.IncomingDamage` is on by default and goes to the settings as it is.
- **Action list.** `simfell` gives a profile file with no `actions` line its hero's `Default` action list
  (`CliOptions.WithDefaultActionList`), after the file's text, so a row's profile text has the action list its sim ran.
- **Report profiles.** Each file of `profiles/<patch>/` has the character's lines alone. `tools/write-reports.sh` passes
  `--dungeon Default`. `ProfilesFolderTests` reads each file with `SimcProfile.Parse`, which has no dungeon, setting or
  action line, and checks each file's sim of the CLI's options against the `Default` action list and dungeon.

## Code

- `src/FellowshipSim.Engine/SimProfile.cs`: `SimProfile.Parse`, `SimProfile.Format`
- `src/FellowshipSim.Engine/SimSettings.cs`: `SimSettings.IncomingDamageFor`, `SimSettings.FightFor`
- `src/FellowshipSim.Cli/CliOptions.cs`: `CliOptions.WithDefaultActionList`
- `src/FellowshipSim.UI/Pages/SimPageState.cs`: `SimPageState.IncomingDamage`
- `tools/write-reports.sh`
- `tests/FellowshipSim.Tests/ProfilesFolderTests.cs`
- `tests/FellowshipSim.Tests/PartyHealthTests.cs`
