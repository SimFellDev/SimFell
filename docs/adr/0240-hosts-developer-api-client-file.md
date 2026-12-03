# 0240. A developer's FellowshipLogs API client is the repository's settings.json, copied in by each app's build

Status: Accepted

## Context

The repository's `settings.json` is git-ignored and holds a developer's FellowshipLogs API client. A release and the
deploy build without it.

## Decision

- `FellowshipSim.Desktop.csproj` and `FellowshipSim.Service.csproj` copy `settings.json` beside the app when it exists.
- `MauiProgram.CreateMauiApp` reads `settings.json` from `AppContext.BaseDirectory` as configuration.
- `ServiceApp.Build` adds `settings.json` from `AppContext.BaseDirectory` as optional configuration.
- The `DeveloperSettings` target of `FellowshipSim.Web.csproj` copies `settings.json` to `wwwroot/appsettings.json`, the
  file Blazor reads as configuration. A build without `settings.json` deletes `wwwroot/appsettings.json`.
- A build without `settings.json` has no API client.

## Code

- `src/FellowshipSim.Desktop/FellowshipSim.Desktop.csproj`
- `src/FellowshipSim.Desktop/MauiProgram.cs`: `MauiProgram.CreateMauiApp`
- `src/FellowshipSim.Service/FellowshipSim.Service.csproj`
- `src/FellowshipSim.Service/ServiceApp.cs`: `ServiceApp.Build`
- `src/FellowshipSim.Web/FellowshipSim.Web.csproj`: target `DeveloperSettings`
