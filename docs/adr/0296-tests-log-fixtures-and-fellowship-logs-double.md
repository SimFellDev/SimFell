# 0296. Tests read named log fights and a FellowshipLogs double with the service's paging and selection

Status: Accepted

## Context

- `elarion_character.json` is the Elarion of report pWmcV42K39GHTLQX fight 23 (Wraithtide Vault), as its replay imported
  it.
- Last Lights adds 20% crit chance against enemies below 30% health. A sim's enemies never fall below that threshold.
- FellowshipLogs once answered an events query for report rf7qpV3tATCx86hN fight 6 with no events: one query, and an
  error naming what is missing.
- FellowshipLogs pages events: each page's next timestamp is that of the event after it, so events at that time are in
  both pages.
- FellowshipLogs selects events by query:
  - a `sourceID` query returns events with that actor as source or target;
  - Debuffs or Buffs of Enemies return those auras on enemies;
  - Deaths of Enemies return enemy deaths;
  - Casts of Enemies return enemy casts and begincasts, melee swings (ability Attack) excepted. In T2qLPpmMkrAtJ9B1 fight 18
    the casts query has 1,845 enemy casts of 4,586;
  - a `filterExpression` of types returns events of those types;
  - any other query returns every event, as the party download queries.
- `data/fights` has 76 whole-fight files: 41 of patch 0.5.1.0 (`GamePatch.Current.Covers` of the report's start) and 35
  of earlier days. The pattern-model measurements rest on that count.
- Fight 3 of 2FWA9pVC1MjLKTzv (Stormwatch) has `friendlyPlayers` 5, 4, 2 and 1, and `combatantinfo` for 2, 4 and 5 alone.
  Player 1 is Faeyurae the Mara, with 228 hits taken.
- In fight 5 of b649dhNptyW132Tm the fifth friendly player is Shadowelit with hero Unknown, beside Shadowelit the Xavian.

## Decision

- `ElarionTalentSmokeTests` uses the character of the pWmcV42K39GHTLQX fight 23 replay (`elarion_character.json`).
- `ElarionTalentSmokeTests` checks Last Lights on `Hero.CritChanceAgainst` with enemies at 29% and 31% health.
- `FellowshipLogsDownloadTests` covers the answer with no events.
- `FellowshipLogsFromFight` pages and selects events as FellowshipLogs does, and its `playerDetails` answer is the
  file's.
- `FightImportTests.The_Whole_Fight_Files_Of_The_Patch_Are_The_Readers_41` runs on the 76 files alone.
- `FightPartyTests.NoCombatantInfoFile` is `2FWA9pVC1MjLKTzv_fight3.raw.json`, the one whole-fight file with a member
  with no `combatantinfo`. It is of patch 0.5.1.0, so the test reads its party alone.
- `FightPartyTests.EternalFile`, `PCyzqnLDHxkdfwFB_fight15.raw.json` of patch 5.2.0, has the profile of a fight with such a
  member: `WholeFightFiles.WithoutCombatantInfo` takes its Mara's `combatantinfo` out of the bytes in memory.
- `FightPartyTests` expects `FightParty.Read` to leave actor 1 of b649dhNptyW132Tm fight 5 out of the party.

## Code

- `tests/FellowshipSim.Tests/ElarionTalentSmokeTests.cs`: `ElarionTalentSmokeTests`
- `tests/FellowshipSim.Tests/FellowshipLogsDownloadTests.cs`: `FellowshipLogsDownloadTests`
- `tests/FellowshipSim.Tests/FellowshipLogsFromFight.cs`: `FellowshipLogsFromFight.Selects`
- `tests/FellowshipSim.Tests/FightImportTests.cs`: `FightImportTests.The_Whole_Fight_Files_Of_The_Patch_Are_The_Readers_41`
- `tests/FellowshipSim.Tests/FightPartyTests.cs`: `FightPartyTests.NoCombatantInfoFile`,
  `FightPartyTests.EternalFile`
- `tests/FellowshipSim.Tests/WholeFightFiles.cs`: `WholeFightFiles.WithoutCombatantInfo`
