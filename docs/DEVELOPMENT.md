# Development

[Architecture](ARCHITECTURE.md) has the projects and folders.

## Requirements

- [.NET 10 SDK](https://dotnet.microsoft.com/download)
- [Node.js](https://nodejs.org) with npm, for the code editor and the report client
- The [Aspire CLI](https://aspire.dev), to run the web app
- The .NET MAUI workload (`dotnet workload install maui`), to build the desktop app

## Build and test

```
dotnet build -c Release
dotnet test -c Release
```

The tests also replay every fight in `data/fights` and rewrite its review page.

CI also runs these checks:

```
# no code comments
dotnet run tools/comments.cs -- check
# the code conventions (CONVENTIONS.md)
dotnet run tools/conventions.cs -- check
# every static constructor of the browser app's Debug build, in headless Chrome or Edge
dotnet build src/FellowshipSim.Web -c Debug
node tests/wasm/static-constructors.mjs src/FellowshipSim.Web/bin/Debug/net10.0
```

The game data classes are generated and committed:
[Regenerating the game data](ADDING_A_HERO.md#regenerating-the-game-data).

## FellowshipLogs access

A user signs in with **Sign in with FellowshipLogs**. A developer can use an API client of their own in one of these
places:

- the environment: `FELLOWSHIPLOGS_CLIENT_ID` and `FELLOWSHIPLOGS_CLIENT_SECRET`
- the user secrets, in development: `dotnet user-secrets set FELLOWSHIPLOGS_CLIENT_ID ... --id simfell`, and the same for
  the secret
- the git-ignored `settings.json` at the repository's root, which every app's build copies in:
  `{ "FELLOWSHIPLOGS_CLIENT_ID": "...", "FELLOWSHIPLOGS_CLIENT_SECRET": "..." }`

## Run the web app

```
aspire run
```

Open http://simfell.dev.localhost:5000. On macOS, AirPlay Receiver has port 5000: turn it off in System Settings >
General > AirDrop & Handoff.

To replay a fight, paste a FellowshipLogs report link on **Log Replay** and click a player.

## Run the desktop app

```
dotnet run --project src/FellowshipSim.Desktop -c Release -f net10.0-windows10.0.19041.0
```

On macOS the target framework is `net10.0-maccatalyst`. The data folder is `FellowshipSim` in your local application data.

## Run the browser app

```
dotnet run --project src/FellowshipSim.Web
```

A build saves signed-in users' sims online with the reports service's addresses in `-p:ReportsApiAddress=<ApiUrl>` and
`-p:ReportsAddress=<ReportsUrl>` (`deploy/aws/README.md`).

To build it as the site has it:

```
dotnet publish src/FellowshipSim.Web -c Release -p:RunAOTCompilation=true -o publish
dotnet run tools/bundle-browser-app.cs -- publish/wwwroot
```

## Release

The **Release** workflow is run by hand from Actions. **Web app** publishes the browser app to
https://simfelldev.github.io, and **Desktop app and VS Code extension** publishes to SimFellDev/SimFell-Releases. A run
tags its commit `v<version>`, and a second run on that commit has the same version.

## Exact replay and free dice

- **Exact replay** (the review pages): every crit, proc, target, landing time, damage amount and tick time is the log's,
  and each logged value is checked against the engine's range. It shows which mechanic is wrong.
- **Free dice**: only the casts follow the log, and the engine rolls the rest many times. It shows overall accuracy.

Free dice runs from the tests, over downloaded fights:

```
FREEDICE_REVIEW=all FREEDICE_ITERATIONS=1000 dotnet test tests/FellowshipSim.Tests -c Release --filter FreeDice
```

`FREEDICE_REVIEW` is `all` or a review ID from `data/reviews` (`yMAZVJL9hTpFjqbC_fight7_p1`). `FREEDICE_SEED` is the first
seed (1), or `random`.

## Tools

```
# a hero's current-patch fights into data/fights; --party downloads every member's events
dotnet run tools/fetch-fights.cs -- --hero Rime --count 15
dotnet run tools/fetch-fights.cs -- --hero Helena --count 5 --party --dungeon "Cithrel's Fall"

# the reports site's folder
dotnet run tools/reports-index.cs -- site

# one browser worker's memory and time in Node, from an AOT publish (benchmarks/README.md)
node benchmarks/wasm/worker-memory.mjs publish sim:1000 review:data/fights/<fight>_p<player>.raw.json:<player>
```
