# 0238. A sim worker downloads, keeps and reads each fight, and the page receives the result alone

Status: Accepted

## Context

A fight is hundreds of MB once read, more than the page has room for beside the app. A party file is 17 to 99 MB. A
`MemoryStream` doubles its buffer as it grows, copying each buffer into the next, and ends with up to twice the fight's
size. A review's script, page, summary text, hits and findings are tens of MB. As JSON string values, each one's escaping
rents buffers several times its size, and the shared array pool keeps them for the worker's life. A download's resumed
frame holds the file's bytes.

## Decision

- `WorkerFightReviewer` has a sim worker download and replay the fight, and the review alone returns to the page.
- `WorkerFightImporter` has a sim worker download and import the party file, and the profile's text alone returns. The
  party file is read on the worker alone. `SimWorkerPool.ImportPartyFightAsync` calls `SimWorker.ImportPartyFight`.
- `FightDownload` collects a downloaded fight's UTF-8 JSON in 1 MB chunks and copies them once into an array of the
  fight's exact size (`FightDownload.ToArray`).
- `ReviewReply` passes from worker to page as bytes (`ReviewReply.ToBytes`).
- `SimWorker.ReviewFight` and `SimWorker.ImportPartyFight` download with the signed-in user's token, else a developer's
  API client. They keep the file in the browser's storage (`sim/fights.js`) for the next replay or import of the fight.
  The page's memory never has the file.
- `SimWorker.ImportPartyFight` turns a failed download into the import's problem (the `ImportedProfile` error).
- `SimWorker.ReviewFight` and `SimWorker.ImportPartyFight` run the replay or `FightImport` on a stack of its own
  (`Task.Run`), outside the download's resumed frame.
- `SimWorker.Download` leaves the fight in the `RawFightHolder` alone once it returns, so no frame of the replay holds
  it. It also saves the bytes to the browser's storage.
- `SimWorker.SaveFight` stores the fight's UTF-8 JSON in the browser's storage for the next replay.
  `SimWorker.SavePartyFight` stores the party file's under the `fightKey` (`ReplayLibrary.PartyFightId`) for the next
  import. The script copies the bytes before it returns, so the `ArraySegment` is free after the call.

## Code

- `src/FellowshipSim.Web/WorkerFightReviewer.cs`: `WorkerFightReviewer`
- `src/FellowshipSim.Web/WorkerFightImporter.cs`: `WorkerFightImporter`
- `src/FellowshipSim.Web/FightDownload.cs`: `FightDownload.ToArray`
- `src/FellowshipSim.Web/ReviewReply.cs`: `ReviewReply.ToBytes`
- `src/FellowshipSim.Web/SimWorker.cs`: `SimWorker.ReviewFight`, `SimWorker.ImportPartyFight`, `SimWorker.Download`,
  `SimWorker.SaveFight`, `SimWorker.SavePartyFight`
- `src/FellowshipSim.Web/SimWorkerPool.cs`: `SimWorkerPool.ImportPartyFightAsync`
