# 0237. BrowserDataFolder keeps the data folder in memory with an IndexedDB copy, without fights

Status: Accepted

## Context

A fight is hundreds of MB once read. Each review page is several MB, and all of it is in the page's memory. An earlier
app version kept fights in the browser's storage, and an earlier version let a visitor save an API client. The browser
app has no address serving review pages.

## Decision

- `BrowserDataFolder` keeps the data folder in the browser runtime's in-memory file system at `BrowserDataFolder.Root`.
  `storage.js` copies each file to IndexedDB. `BrowserDataFolder.RestoreAsync` restores the copies at start, and
  `BrowserDataFolder.KeepSaving` saves changes every couple of seconds.
- The browser keeps the newest `SimResultLibrary.DefaultKeep` sims and `BrowserDataFolder.KeptReviews` reviews.
  `KeptReviews` is 10.
- `BrowserDataFolder.NotKept` lists raw fights (`fights/`), replay scripts (`scripts/`) and `settings.json`. A sim worker
  downloads and replays a fight (`WorkerFightReviewer`) and keeps the newest fights in its own store (`sim/fights.js`).
  The page never loads that store.
- `BrowserDataFolder.RestoreAsync` removes the stored entries under `NotKept` keys without reading them.
- `BrowserReviewPages` returns `about:blank` for every review page. The review view (`reviewView.js`) reads each page's
  file from the data folder through .NET when the address does not load.

## Code

- `src/FellowshipSim.Web/BrowserDataFolder.cs`: `BrowserDataFolder.Root`, `BrowserDataFolder.KeptReviews`,
  `BrowserDataFolder.NotKept`, `BrowserDataFolder.RestoreAsync`, `BrowserDataFolder.KeepSaving`
- `src/FellowshipSim.Web/BrowserReviewPages.cs`: `BrowserReviewPages`
