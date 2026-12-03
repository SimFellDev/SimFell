# 0248. Raw fight files are written as they download and read without a second copy

Status: Accepted

## Context

A long fight's events as one tree exceed 1 GB, more than the browser app's worker has. A `JsonDocument` parsed from a
stream copies the text into rented buffers, doubling the memory as it reads.

## Decision

- `FellowshipLogsReports.DownloadFightAsync` (the player overload) writes each page of the player's events as it arrives
  and merges the held events of the other streams by time, with the player's events first at equal times.
- `ReplayLibrary.GetRawFightFileAsync` downloads into `path + ".part"` and moves the file to its final path once whole,
  so a failed download leaves no raw fight file.
- `ReplayLibrary.GetRawFightDocumentAsync` reads the file with `File.ReadAllBytesAsync` and parses the bytes in place.
- A raw fight's file name in the fights folder is `<report code>_fight<fight ID>_p<player ID>.raw.json`, and a
  whole-party file's is `<report code>_fight<fight ID>.raw.json`. `ReplayLibrary.RawFightName` parses them.

## Code

- `src/FellowshipSim.Logs/FellowshipLogsReports.cs`: `FellowshipLogsReports.DownloadFightAsync`
- `src/FellowshipSim.Logs/ReplayLibrary.cs`: `ReplayLibrary.GetRawFightFileAsync`,
  `ReplayLibrary.GetRawFightDocumentAsync`, `ReplayLibrary.RawFightName`
