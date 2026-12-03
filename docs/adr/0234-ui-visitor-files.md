# 0234. A visitor's files are keys in the IBlobStore, and the data folder's apls folder is shared

Status: Accepted

## Context

A web visitor's files are under `visitors/<id>/` in the `IBlobStore`, and the desktop user's files are directly in the
data folder. A folder's list shows every file in it, including files saved by hand or by an earlier version. A data
folder's path names the user, and a streamer's screen shows whatever a page shows.

## Decision

- `IBlobStore` holds text files by key, such as `visitors/<id>/results/<job id>.json`. A key is segments joined by
  `/`. Each segment starts with a letter or digit and has only letters, digits, spaces, `.`, `_` and `-`. A key breaking
  that rule throws `ArgumentException`. `DiskBlobStore` keeps the files in a folder.
- `IBlobStore.ListAsync` returns every key under the folder prefix at any depth.
- `ActionListStore` keeps a visitor's own lists at `apls/<hero>/<name>.simc` in the `IBlobStore`. For the data
  folder's owner that is the data folder's apls folder. A web visitor also reads the shared lists in that folder.
- `ActionListStore.SharedDirectory` is the data folder's apls folder: the shared lists on the web, and the desktop
  user's own lists.
- `ActionListEntry.Shared` marks a list in the shared apls folder, which a web visitor reads and never changes.
  `ActionListEntry.BuiltIn` marks a list built into the engine (`Core.APL.DefaultActionLists`), which every visitor
  reads.
- `ActionListStore.IsStoredName` is looser than `IsValidName`, because a list shows every file in its folder. Reading
  and deleting therefore accept any stored name.
- `DungeonStore` keeps a visitor's dungeons as `.simc` dungeon profiles at `dungeons/<name>.simc` in the `IBlobStore`.
  For the data folder's owner that is the data folder's dungeons folder. The dungeons built into the engine come from
  `DefaultDungeons`.
- `VisitorReviews`: review files are in the `ReplayLibrary`'s reviews folder. A web visitor's review is theirs once
  `reviews/<review id>` for it is in the `IBlobStore`. The data folder's owner has every review in the folder.
- `IDataFolder` opens the data folder in the computer's file manager, for an app on its user's own computer (the
  desktop app, the one-person web app). Pages offer this and never show the folder's path, because the path names the
  user. A host serving other people's browsers registers no `IDataFolder`.

## Code

- `src/FellowshipSim.UI/Services/IBlobStore.cs`: `IBlobStore`, `IBlobStore.ListAsync`
- `src/FellowshipSim.UI/Services/ActionListStore.cs`: `ActionListEntry.Shared`, `ActionListEntry.BuiltIn`,
  `ActionListStore`, `ActionListStore.SharedDirectory`, `ActionListStore.IsStoredName`
- `src/FellowshipSim.UI/Services/DungeonStore.cs`: `DungeonStore`
- `src/FellowshipSim.UI/Services/VisitorReviews.cs`: `VisitorReviews`
- `src/FellowshipSim.UI/Services/IDataFolder.cs`: `IDataFolder`
