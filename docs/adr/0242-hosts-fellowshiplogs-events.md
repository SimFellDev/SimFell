# 0242. FellowshipLogsReports reads a fight's events as the API pages and selects them

Status: Accepted

## Context

In the FellowshipLogs events query, `sourceID` 0 is every source and an empty `filterExpression` is every event. With a
player's `sourceID` the API returns the events having that player as source or as target. Each page starts at the
previous page's `nextPageTimestamp`, so it repeats the previous page's last events at that time. JSON strings have no raw
line breaks, so a line break in an event is between tokens. A character's name also logs as an "Unknown" actor. A buff
another player gives scales with the giver's ranks. The tank reaches each pack first. A death's table entry also has the
damage and events before the death.

The party download requests every event with `Friendlies` hostility and no `sourceID`. The 56 whole-fight files in
data/fights downloaded this way have 190,370 enemy-to-player damage events (`RawHitType` counts: Hit 132,275, Critical
1,316, Miss 5,099, Block 18,997, Dodge 10,879, Parry 21,804), so the request returns the enemies' events.

## Decision

- `ReportPlayer.Id` is the report's actor ID, the `source` value in a FellowshipLogs link.
- `EventStream`: `SourceId` 0 selects every source, `DataType` is an `EventDataType` name, `HostilityType` is `Friendlies`
  or `Enemies`, and an empty `FilterExpression` selects every event.
- `FellowshipLogsReports.FightStreams` are the events of a fight a player's replay reads besides the player's own:
  - buffs and debuffs on enemies (external auras, and each enemy's health and lifetime);
  - enemy deaths;
  - enemy casts (each enemy's arrival);
  - the `dungeonstart` event (the affixes) and every player's `combatantinfo`.
- `FellowshipLogsReports.ReadEventsAsync` with `dropRepeatedTail` leaves out each page's repeats of the previous page.
- `EventsPage.WriteEvent` serializes an event with a line break again in compact form, and writes any other event raw.
- `FellowshipLogsReports.DownloadFightAsync` downloads the fight's whole party: every event of the fight (`dataType: All`
  with resources, `Friendlies` hostility, no `sourceID`), the enemies' events included.
- `FellowshipLogsCharacters.GetCharacterAsync` takes the character's player in a fight from the fight's
  `friendlyPlayers`, matched by name.
- `FellowshipLogsReports.ContactPlayer` takes the fight's first tank from FellowshipLogs' `playerDetails` (tanks,
  healers, dps), since the tank shows each enemy's first contact. With no tank it takes the first damage dealer, then the
  first healer.
- `FellowshipLogsReports.GetDungeonFightAsync` keeps each death's actor, instance, creature, name and time alone. Its
  JSON has:
  - `report_code`, `report_start_time` and `log_version` (null when none);
  - `fight`: id, name, `startTime`, `endTime`, `difficultyLevel`, `gameZone` id and name, `enemyNPCs` id and `gameID`;
  - `affixes`: the `dungeonstart` event's affix IDs, empty when none;
  - `enemy_deaths`: actor id, instance, `gameID`, name, timestamp;
  - `contact_player`;
  - `enemy_contacts`: actor id, instance, the first event's timestamp with the enemy's x and y there, the last event's
    timestamp.

## Code

- `src/FellowshipSim.Logs/FellowshipLogsReports.cs`: `ReportPlayer.Id`, `FellowshipLogsReports.EventsQuery`,
  `FellowshipLogsReports.FightStreams`, `FellowshipLogsReports.ReadEventsAsync`, `FellowshipLogsReports.ContactPlayer`,
  `FellowshipLogsReports.GetDungeonFightAsync`, `FellowshipLogsReports.DownloadFightAsync`
- `src/FellowshipSim.Engine/Replay/RawHitType.cs`: `RawHitType`
- `src/FellowshipSim.Logs/EventStream.cs`: `EventStream`
- `src/FellowshipSim.Logs/EventsPage.cs`: `EventsPage.WriteEvent`
- `src/FellowshipSim.Logs/FellowshipLogsCharacters.cs`: `FellowshipLogsCharacters.GetCharacterAsync`
