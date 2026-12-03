# 0213. The app downloads only the part of a logged fight each import needs

Status: Accepted

## Context

A long fight's events as a `JsonNode` tree take over a GB of memory. A fight's first download for a review takes a minute
or more. The browser app's page keeps no fight in its memory. Players of a hero the engine does not have yet still have
builds.

## Decision

- `CharacterImport` reads a player's build from the fight's `combatantinfo` event through `CharacterReader`. A fight
  already downloaded for a replay (`ReplayLibrary`) is read from disk. Otherwise FellowshipLogs is asked for that one
  event alone.
- `CharacterImport` reads the downloaded fight as a `JsonDocument` in place, because the fight's events as a `JsonNode`
  tree take over a GB of memory for a long fight.
- `DungeonImport` reads a logged run's dungeon through `DungeonReader` from the fight's enemy deaths and one player's
  damage events, without the fight's other events (`FellowshipLogsReports.GetDungeonFightAsync`).
- `DiskFightReviewer` downloads the player's fight to the data folder and keeps the file for the next review.
- `IFightReviewer` gets a logged fight and replays one player for `ReviewJobs`. `DiskFightReviewer` downloads the fight
  to the data folder and replays it with the engine. The browser app downloads and replays it on a sim worker, so the
  fight never sits in the page's memory.
- `IFightImporter` gets a logged fight's party file and imports one player into a profile for `FightLinkImport`.
  `DiskFightImporter` downloads the party file to the data folder and imports it with the engine. The browser app
  downloads and imports it on a sim worker, so the fight never sits in the page's memory.
- `ImportCard.BuildOnlyHeroes` lets a player of a hero the engine does not have yet be picked, for their build alone. The
  build editor takes that pick, and a replay never does.
- `ImportPageState.ShowAllFights` true lists every fight of a report whose link names one fight. False lists that fight
  alone.

## Code

- `src/FellowshipSim.UI/Services/CharacterImport.cs`: `CharacterImport`
- `src/FellowshipSim.UI/Services/DungeonImport.cs`: `DungeonImport`
- `src/FellowshipSim.UI/Services/DiskFightReviewer.cs`: `DiskFightReviewer`
- `src/FellowshipSim.UI/Services/IFightReviewer.cs`: `IFightReviewer`
- `src/FellowshipSim.UI/Services/IFightImporter.cs`: `IFightImporter`
- `src/FellowshipSim.UI/Replay/ImportCard.razor`: `ImportCard.BuildOnlyHeroes`
- `src/FellowshipSim.UI/Replay/ImportPageState.cs`: `ImportPageState.ShowAllFights`
