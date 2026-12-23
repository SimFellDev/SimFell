# Architecture

## Projects

| Project | Contents |
| --- | --- |
| `FellowshipSim.Core` | the simulation, heroes, gear, dungeons, action lists (`APL/`) and `.simc` characters (`Import/`). No reference to logs or replays |
| `FellowshipSim.Core.Generators` | build-time source generator of `Catalog`'s class lists, and analyzers |
| `FellowshipSim.Codex.Generators` | generators of the committed game data classes ([Adding a hero](ADDING_A_HERO.md#where-game-values-come-from)) |
| `FellowshipSim.Logs` | the FellowshipLogs client, and the data folder's fights and reviews. No reference to the engine |
| `FellowshipSim.Engine` | `ISimEngine` and `LocalSimEngine`, `SimProfile`, exact replay and free dice (`Replay/`), the job queue (`Jobs/`) and the `.simc` language (`Simc/`) |
| `FellowshipSim.EngineServer` | `LocalSimEngine` over HTTP, for FellowshipSim.Service alone (bearer `EngineKey`) |
| `FellowshipSim.UI` | every page, component, style and app service |
| `FellowshipSim.Service` | the web app (Interactive Server); `RemoteSimEngine` calls the engine server |
| `FellowshipSim.AppHost` | Aspire: runs the engine server and the web app |
| `FellowshipSim.Desktop` | the .NET MAUI app, engine in-process |
| `FellowshipSim.Web` | the browser app (WebAssembly), sims and replays on web workers |
| `FellowshipSim.Cli` | `simfell` |
| `FellowshipSim.Reports` | the HTML report page: C# and a Vue client in `client/` |
| `FellowshipSim.ReportsService`, `FellowshipSim.ReportContracts` | the saved reports' Lambda functions (Native AOT), and the types they share with the UI |
| `FellowshipSim.LanguageServer`, `FellowshipSim.VsCode` | the `.simc` language server and its VS Code extension |

## Simulation

- `Engine/SimulationKernel` is the event queue, `SimulationContext` the state of one run, `MonteCarloSimulator` the
  iterations.
- Every random outcome, each hit's damage and each logged periodic tick's time go through `IOutcomeSource`:
  `RandomOutcomeSource` (dice), `LogOutcomeSource` (exact replay) and `FreeDiceOutcomeSource` (free dice).
- `Catalog` has every hero, talent and piece of content from class lists written at build time. A new class with its ID
  constant and a public parameterless constructor needs no registration.
- Talents attach to the hero in `Bind`. Abilities never check for talents.
- An action list is parsed with Superpower. A traced program (`AplProgram.BindTraced`) keeps each decision for the APL
  Debugger, and its fight has the same casts as an untraced one.

## Engine boundary

- `ISimEngine` is every call a frontend makes. Every argument and result round-trips through JSON
  (`SimEngineContractTests`).
- A sim's job is its profile text alone. The Sim page writes every option into it, and the CLI adds lines at its end.
- Everything a replay needs to read a log is in `Replay/`, and none of it is in Core.
- Hosts that run fights in-process copy the engine server's runtime options (`CallCountingDelayMs=0`, server GC, no
  concurrent GC). Without them fights take about 2.5 times as long.

## UI

- Pages run in Interactive Server, BlazorWebView and WebAssembly, so no component uses `HttpContext` or static server
  rendering.
- Every link inside the app goes through `IAppViews`, since the desktop app has no router.
- Every job has an owner. Components reach the queue only through `VisitorJobs`. A job's work outlives its circuit, so it
  captures singletons and values only.
- A web visitor is one browser (a cookie) with its files under `visitors/<id>/` in the `IBlobStore`. The desktop and
  browser apps have one visitor, `Visitor.DataFolderOwner`, with its files directly in the data folder.
- Page state is scoped to the circuit or window, so a page keeps its input while another shows.
- Tooltips are the app's own: `data-tooltip` for text, `Shared/Tooltip` for markup, and `Build/CodexTooltips` for the
  codex's card of a game entity. No element has a `title` (`TooltipTests`).
- A component's styles are in `X.razor.css`; `wwwroot/css/app.css` has colours, fonts and element defaults, and
  `wwwroot/css/design-system.css` the classes several components share.
- FellowshipLogs access is the host's API client (environment, `simfell` user secrets or `settings.json`), or a user's
  own sign-in (OAuth with PKCE, `LogsSignIn`), which goes first and spends that user's points.

## Browser app

- `WorkerSimEngine` spreads a sim's chunks over web workers, each a .NET runtime of its own, and the result is the same as
  `LocalSimEngine`'s.
- A replay downloads and reads its fight on a worker, so the page never holds one. A runtime's memory never shrinks, so
  that worker stops when its calls are done.
- The data folder is in memory with a copy in IndexedDB (`BrowserDataFolder`).
- The site has the runtime's files as one hashed bundle (`tools/bundle-browser-app.cs`), which `wwwroot/bundle.js`
  downloads and checks. `wwwroot/splash.js` starts Blazor and explains a failed start.
- A signed-in user's sims are also saved to the reports service (`SavedReports`, `deploy/aws`) and open for anyone at
  `/report/{id}`.

## Reports

- After a change to `SimReportData`'s records, run `SimReportTypesTests` with `SIMFELL_WRITE_REPORT_TYPES=1`: it writes
  `client/src/simReport.ts`. `npm test` in `client/` runs the client's tests.
- `tools/write-reports.sh <patch>` writes a patch's reports, and `tools/reports-index.cs` the GitHub Pages site. The
  Reports and Release workflows run in `SimFellDev/SimFell` alone.

## Folders

| Folder | Contents |
| --- | --- |
| `data/` | local, not committed: `fights/`, `scripts/` (replay scripts), `reviews/`, `results/` (finished sims), `apls/`, `dungeons/`, `profiles/`, `accuracy/`; for the web app `visitors/` and `keys/` (cookie keys) |
| `profiles/<patch>/` | committed: a profile of every hero for a patch, the character's lines alone |
| `reports/` | git-ignored: the reports of `profiles/` |
