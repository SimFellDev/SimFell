# 0250. ServiceApp hosts the web app and the one-person app

Status: Accepted

## Context

Windows 10 and 11 include .NET Framework 4.8. SignalR's default message limit is 32 KB, and a pasted profile or action
list reaches the circuit as one message. The one-person app stores its first run's cookie keys unencrypted, on one
person's machine with their own cookie. A review page changes with each review run. Health check endpoints outside
Development have security implications (https://aka.ms/aspire/healthchecks).

## Decision

- `FellowshipSim.Launcher` builds `SimFell.exe` on .NET Framework 4.8, so the launcher is a few KB and needs nothing
  installed. `SimFell.exe` is beside the `Runtime` folder (the published web app).
- The launcher's `Program` starts `Runtime\FellowshipSim.Service.exe` with `--Local=true` and its own arguments, then
  exits. The app runs in its own console window and opens the browser on itself. Closing that console window stops it.
- `ServiceApp.Build` sets `ApplicationName` to the Service assembly's name. The application name picks the assembly whose
  static assets are served, also when another program hosts the app.
- `ServiceApp.Build` sets `ContentRootPath` to `AppContext.BaseDirectory` in the one-person app, so the app finds its
  `wwwroot` beside it from any start folder.
- The one-person app's log filter shows warnings and errors alone, with no DataProtection warning about the unencrypted
  cookie keys.
- The SignalR hub's `MaximumReceiveMessageSize` is 1 MB.
- `App.razor` preconnects to `https://cdn.codex.fellowshipanalyzer.com`, the game data CDN of every game icon, so the
  connection opens before the first icon request.
- The `SimFellVersion` assembly metadata comes from the Release workflow (`-p:SimFellVersion=0.1.0`). The one-person app
  compares it with the latest release (`ServiceApp.AppVersion`).
- The configuration key `PretendLatestVersion` (`--PretendLatestVersion=0.2.0`) makes `AppUpdates` act as if that version
  were released, to show the update banner without a release.
- `ServiceApp.ReviewFileAsync` serves the reviews the visitor ran alone. Another visitor's review is not found. Its reply
  has `Cache-Control: no-cache`.
- `Extensions.MapDefaultEndpoints` maps `/health` and `/alive` in the Development environment alone.

## Code

- `src/FellowshipSim.Launcher/FellowshipSim.Launcher.csproj`
- `src/FellowshipSim.Launcher/Program.cs`: `Program.Main`
- `src/FellowshipSim.Service/FellowshipSim.Service.csproj`
- `src/FellowshipSim.Service/ServiceApp.cs`: `ServiceApp.Build`, `ServiceApp.ReviewFileAsync`, `ServiceApp.AppVersion`
- `src/FellowshipSim.Service/Components/App.razor`: `link rel="preconnect"`
- `src/FellowshipSim.ServiceDefaults/Extensions.cs`: `Extensions.MapDefaultEndpoints`
