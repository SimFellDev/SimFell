# Architecture

This page has each project of the solution, its main types and the rules between projects, then the data folder, the
profiles and the reports. [Codex generators](CODEX_GENERATORS.md) has the generated game data classes, and
[Adding a hero](ADDING_A_HERO.md) has the engine's layout and hook tables.

## FellowshipSim.Core

**FellowshipSim.Core** is the simulation and has no reference to logs or replays. `Engine/SimulationKernel` is the
event queue; `SimulationContext` is the state for one run; `MonteCarloSimulator` runs iterations. A tank's or a
healer's fight with incoming damage has the damage pattern (`Engine/DamagePatternRun`): generic hits of the profile's
`incoming_hit` lines, or of the default list `DamagePatternDefaults`, by boss and trash phase. Every random
outcome (crit, proc, spread, travel time), each hit's damage (`Land`) and each periodic tick's time with a damage log ID
(`TickAt`) go through `IOutcomeSource`. `RandomOutcomeSource` rolls dice;
`LogOutcomeSource` (exact replay) and `FreeDiceOutcomeSource` (free dice) in FellowshipSim.Engine are the other two.
`Import/SimcProfile` reads and writes `.simc` character profiles. A sim's profile (`FellowshipSim.Engine/SimProfile`) is
the character's lines and action list, the `SimSettings` lines and a dungeon fight's dungeon lines, in any order. The
last line of a setting wins, and the last dungeon replaces the ones before. The Sim page writes every option into it, a
sim's job is that text alone, and the CLI's options are lines added at its end.

## Catalog

**Catalog** (`Core/Catalog.cs`) has every hero, talent, augmentation (aspect, sigil, protective enchant), glyph, relic
passive, legendary, weapon and dungeon affix. `CatalogGenerator` (FellowshipSim.Core.Generators) writes its class lists
at build time, and `Catalog` reads each ID from an instance. A new class with its ID constant and a public
parameterless constructor needs no registration.

## Talents

**Talents** attach to the hero in `Bind` through events and multiplier lists on `Hero` and `Ability`. Abilities never
check for talents.

## APL

**APL** (`Core/APL`) is a simc-style action-list grammar parsed with Superpower, plus a formatter.
`AplProgram.TryAct` runs each decision with an `IAplDecisionTrace` struct: `NoDecisionTrace` in a sim, and
`LoggedDecisionTrace` in a program from `AplProgram.BindTraced`. That program's `APL/Debugging/AplDecisionLog` keeps
each decision's hero, enemies, steps and the values of each expression (`AplProbe`). `MonteCarloSimulator.TraceFight`
fights one fight of a run with such a program (`AplFightTrace`); its casts are `RollFight`'s for every hero
(`AplFightTraceTests`).

## FellowshipSim.Engine

**FellowshipSim.Engine** is a class library. `ISimEngine` is every call a frontend makes: heroes, action-list
vocabulary, checks, parse and write, reviews, fight imports, sims and traced fights. `LocalSimEngine` runs them in-process. Every argument and result
round-trips through JSON (`SimEngineContractTests`). `Replay/PatternReader` reads a whole-fight file's `incoming_hit`
lines, `Replay/PartyLevels` each member's hits by level (`PatternFidelityTests`, `PartyTermMeasureTests`), and `ImportFightAsync` (`Replay/FightImport`) writes a profile's dungeon, party and pattern from a whole-fight
file as one of its players, with an unreadable fight's problem in its `ImportedProfile`. `Replay/` has replay-script building from a logged fight, exact
replay, free dice, their HTML review pages, and everything a replay needs to read a log (`LogResources`,
`ProcEvidence`, `ClassTuningHistory`, `PartyBuffs`); none of it is in Core. `Jobs/SimJobQueue` runs sims and reviews
as jobs with progress, a few at once, the rest queued. A `SimProfileReport` has the sims of several profiles: a
`SimProfileReportRow` for each (hero, role, profile name, DPS, HPS and DTPS, and the profile text, so a sim of a
row's `Profile` has the row's numbers), built by `SimProfileReportRow.Of` from a profile's text, its `SimProfile`
and its `SimResult`. FellowshipSim.Reports's
`SimProfileReportWriter` writes it as one HTML page. Its head has the fight, iterations, target
error and seed every row shares, read from the rows' profile texts (`SimProfileReportHead.Of`).

## FellowshipSim.Reports

**FellowshipSim.Reports** writes the HTML page of a `SimProfileReport` (`SimProfileReportWriter`): the bar
charts and the table in C#, and each profile's sim report in Vue and TypeScript from `client/`, with its
`SimReportData` as JSON in the page. Its build runs `client/`'s npm build and embeds `dist/report.js` and
`dist/report.css`, and writes the app's bundle to FellowshipSim.UI's `wwwroot/lib/report` for `Jobs/SimJobResult`. `client/src/simReport.ts` is `SimReportData`'s records as TypeScript: after a change to them, run
`SimReportTypesTests` with `SIMFELL_WRITE_REPORT_TYPES=1`. `npm test` in `client/` runs the client's tests.

## FellowshipSim.EngineServer

**FellowshipSim.EngineServer** is `LocalSimEngine` over HTTP. A sim streams NDJSON (`SimStreamLine`). Every request
needs the bearer `EngineKey`; AppHost generates it per run and gives it to FellowshipSim.Service alone.

## FellowshipSim.UI

**FellowshipSim.UI** (Razor class library) has every page, component and style, and the app services: `ReplayLibrary`
access, FellowshipLogs settings and report lookup, saved action lists (`ActionListStore`), finished sims
(`SimResultLibrary`), each visitor's reviews (`VisitorReviews`), review jobs and the job queue. Every job has an owner,
and `SimJobQueue` lists, reads, cancels and removes a job for its owner alone; components reach the queue only through
`VisitorJobs`, the queue as one `Visitor` sees it. A web visitor is one browser (a cookie, `VisitorIdentity` in the
Service), and their files are under `visitors/<id>/` in the `IBlobStore` (`DiskBlobStore` in the data folder). The
desktop user is `Visitor.DataFolderOwner`: their files are directly in the data folder (`results/`, `apls/`, every
review). A web visitor reads the shared `data/apls` lists without
changing them. A job's work outlives its circuit, so it captures singletons and values only. `AddSimFellUI` registers
them with each page's state, scoped to the circuit or window so a page keeps its input while another shows. The host
registers `ISimEngine`, `IReviewPages`, the `Visitor` and its shell: `AddSimFellWebShell` (`Routes` with `Layout/MainLayout`, each page at its
own address) or `AddSimFellDesktopShell` (`Shell/DesktopShell`, a tab per page, job and review page, with ‹ › and an
open list when the result tabs overflow). Both frames have `Jobs/ResultsSidebar`: the queue with live progress, then
the saved sims and reviews. `Shell/AppPage` lists the menu pages; their routes come from each page's `@page`. Every
link inside the app goes through `IAppViews`, since the desktop app has no router. Pages run in Interactive Server and in BlazorWebView, so no component uses `HttpContext` or static server
rendering. The action-list editor is in `Apl/`, with JS only for the code editor (CodeMirror, from `tools/codemirror`), drag and stored-mode work (`wwwroot/apl`);
`wwwroot/shell` scrolls the desktop result tabs. Every tooltip is the app's own: `data-tooltip="..."` for plain text,
`Shared/Tooltip` for markup, both shown by `wwwroot/tooltip` in each frame's `Shared/TooltipLayer`; no element has a
`title` (`TooltipTests`). A game entity's tooltip is codex.fellowshipanalyzer.com's card: the element has
`Build/CodexTooltips`' attributes, the card's address and its request from FellowshipAnalyzer.Codex.SDK's request
records (an ability's with the build's total stats, and its talents and legendary power in `ChangedBy`), and `wwwroot/tooltip` fetches the card with a `QUERY` and paints
it in the same bubble. The APL Debugger (`Debugger/`) is out of the menu: one fight from
`ISimEngine.TraceFightAsync`, stepped decision by decision. A sim result's Replay in debugger opens the sim's typical
fight, and the APL Editor's Debug opens its action list with a build and the Modes tab's fight cards (`Pages/FightCards`)
on its own `SimPageState`; both go through `AplDebuggerState` and `IAppViews.ShowDebugger` (the web app's
`/apl-debugger`, the desktop app's debugger tab).

## FellowshipSim.Service

**FellowshipSim.Service** is the web app: a Blazor Web App (Interactive Server) hosting FellowshipSim.UI. Its
`RemoteSimEngine` calls the engine server. It serves a review's files at `/reviews` to the visitor who ran it alone.
Its FellowshipLogs credentials come from the host's environment, the `simfell` user secrets in development, or the
repository's git-ignored `settings.json`, which the desktop, web and browser apps' builds copy in. No page takes or saves
them. A user signs in instead (`LogsSignIn`, OAuth with PKCE against SimFell's public client in
`FellowshipLogsSignIn`): the host's `ISignInLauncher` runs it (the browser app's page goes to FellowshipLogs and back to
`/signin`; the desktop and local apps' `LoopbackSignInLauncher` catches the way back on 127.0.0.1:47213), the token
sits in the data folder's `signin.json`, and a signed-in user's requests go first and spend their own points.

## FellowshipSim.Desktop

**FellowshipSim.Desktop** is a .NET MAUI Blazor Hybrid app (`net10.0-windows10.0.19041.0`, `net10.0-maccatalyst`)
hosting FellowshipSim.UI, with `LocalSimEngine` in-process and the data folder in local application data. Review
pages come from a WebView2 virtual host on Windows and a URL scheme handler on Mac Catalyst.

## FellowshipSim.Web

**FellowshipSim.Web** is the browser app: Blazor WebAssembly hosting FellowshipSim.UI as a static site (published to
simfelldev.github.io by the Release workflow's web app job), its one visitor `Visitor.DataFolderOwner`. `WorkerSimEngine` runs
sims and replays on web workers (`wwwroot/sim/`), each a .NET runtime of its own calling `SimWorker`'s `[JSExport]`
methods: a sim's chunks (`SimChunks`, `MonteCarloSimulator.RunChunk`) spread over them and combine to the same result
as `LocalSimEngine`'s. A replay downloads its fight and replays it on a worker (`WorkerFightReviewer`, the
browser's `IFightReviewer`), so no fight sits in the page. A runtime's memory never shrinks, so a worker that replayed a
fight stops once its calls are done (`simPool.js`), and the review comes back as bytes (`ReviewReply.ToBytes`). A kept
fight comes in a call of its own (`SimWorker.HoldFight`), and the script's build empties its `RawFightHolder`, so the
replay runs without the raw fight. The data folder is in the runtime's in-memory file system,
copied to IndexedDB (`BrowserDataFolder`). A signed-in user's sims are also saved to the reports service on AWS
(`SavedReports` in FellowshipSim.UI, `deploy/aws`) and open for anyone at `/report/{id}` (`Pages/SimReport`); a
build without the service's addresses (`BuildMetadata`) saves none. `index.html` has the loading page and `wwwroot/splash.js` starts Blazor from
it (plain HTML and script, with no file of the build): a start that fails shows a dialog with Reload and Reset cache,
the error's text closed under them. Reset cache downloads every file of the app again and leaves the data folder. A
file the page names missing from the site is a new version: the dialog's one button, Install update, is Reset cache. The site has the
runtime's files (the assemblies, the native runtime, the ICU data) as one bundle, `_framework/simfell.<SHA-256>.tar.gz`,
from `tools/bundle-browser-app.cs` in the Release workflow, named in `index.html`'s `simfell-bundle` meta.
`wwwroot/bundle.js` downloads it, checks its hash and unpacks it for the page's runtime and each worker's
(`loadBootResource`); a worker takes the browser's copy. With the meta empty (the dev server, a plain publish) the
runtime downloads each file itself.

## FellowshipSim.ReportsService

**FellowshipSim.ReportsService** is the reports service's two Lambda functions as one Native AOT program:
`ReportsFunction` saves, lists, edits and deletes a user's reports (`DynamoReportIndex`, `S3ReportStore`), and
`SwitchFunction` switches the service off and on. `tools/build-reports-service.sh` builds it with Docker. Its JSON types are
in `ServiceJson`, since native code has no reflection serializer. **FellowshipSim.ReportContracts** has the types it shares
with FellowshipSim.UI.

## FellowshipSim.Cli

**FellowshipSim.Cli** is `simfell`: one `LocalSimEngine.SimulateAsync` of a `.simc` profile, result on stdout,
progress on stderr. Its command line is a System.CommandLine root command, `SimfellCommand`: a typed `Option<T>`
property for each option with its description, its value's parser or allowed values, the rules between options in
the command's validator (`Check`), and the library's help and parse errors. `SimfellCommand.Lines` has a
profile line for each sim setting option given, and `CliOptions.Of` reads a `ParseResult` into the `CliOptions`
record. Every parse has `SimfellCommand.ParserConfiguration`, so a value starting with `@` is the value as written.
`Program.cs` sets the command's action and invokes the parse: stderr has the error of each `[name]` token before the
first option (`SimfellCommand.DirectiveErrors`), then the library's `ParseErrorAction` writes the parse's errors,
and `simfell` exits with 2 for either. The action has the library's `CancellationToken`, so Ctrl+C
cancels the run (exit code 130). `--import-fight` and `--player` import a whole-fight file's dungeon, party and pattern into the
profile first, and `--print-profile` writes the profile in place of the sim. With two or more `--profile` options
`Program.cs` sims each profile in turn, each as its own `simfell --profile` would, and `ProgressLine` names the
profile and its place in the run. Their result is a `SimProfileReport` with a row for each profile, its `Profile` the
file's text with the options' lines (`CliOptions.Text`), written as a text table (`TextSummary`), JSON or HTML.
`--format html` with one profile is the page with its one row. `--output` writes any result to a file.

## FellowshipSim.LanguageServer

**FellowshipSim.LanguageServer** is the language server of `.simc` files over stdio, for the VS Code extension in
`src/FellowshipSim.VsCode` (`vscode-languageclient`, packaged per platform with the server self-contained in it). It
has the APL Editor's check (`AplListCheck`) as semantic tokens and diagnostics, and its completion list
(`Core/APL/Editing`: `ListEdits`, `Completions`) on `actions` lines. The character, setting and dungeon lines have
`SimcProfileTokens`, `SimcProfileEdits` and the engine's own parsers: `SimProfile.Problems` reads the text through
`SimProfile.Parse`, one problem per bad line (`SimcLineException`). Their keys are `SimcProfile.Keys`,
`SimProfile.SettingNames` and `DungeonProfile`'s `Keys`, `GroupKeys` and `PullKeys`. `SimcFile` splits a file into its
action list and profile and finds the hero. These and `SimcLanguage` are in FellowshipSim.Engine's `Simc/`, so the
Sim page's incoming damage cards colour and complete their text the same way (`Shared/ProfileLinesField`,
`SimcLanguage.CheckLines` and `CompleteLines`). The extension's token types and colours in `package.json` come from `AplTokenKind` and the `.tok-<kind>`
rules of FellowshipSim.UI's CSS (`ExtensionContributes`, written by `npm run package`; `SimcLanguageServerTests` checks
them).

## FellowshipSim.Logs

**FellowshipSim.Logs** is the FellowshipLogs client and the data folder's fights and reviews. It has no reference to
the engine.

## Styles

Each component has its styles in `X.razor.css` beside `X.razor`. `wwwroot/css/app.css` in FellowshipSim.UI has
colours, fonts and element defaults; `wwwroot/css/design-system.css` has classes several components share.

## Runtime options

The desktop app and the CLI run fights in-process, so they copy the engine server's runtime options: `CallCountingDelayMs=0`, server GC
on and concurrent GC off (Windows only on the desktop app, since Mac Catalyst has no server GC). Without them fights take
about 2.5 times as long.

## Data folder

`data/` is local and not committed: `fights/`, `scripts/`, `reviews/`, `results/`, `apls/`, `dungeons/`, `profiles/`,
and for the web app `visitors/` and `keys/` (the visitor cookie keys).

## Profiles

`profiles/<patch>/<patch>_<hero>.simc` is committed: a profile of every `Catalog` hero for a patch, named after its file
(`profiles/winter-reset/winter-reset_rime.simc` is `rime="winter-reset_rime"`; `winter-reset` is the Winter Reset, 5.2.0). Each file has the character's lines
alone: stats, talents, aspects, sigils, protective enchants, glyphs, gems and gear. `simfell` gives a profile with no `actions` line its hero's built-in
`Default` action list (`CliOptions.WithDefaultActionList`), `tools/write-reports.sh` passes `--dungeon Default`, and
`incoming_damage` is on by default, so a tank or a healer takes incoming damage (`ProfilesFolderTests`).

## Reports

`reports/<patch>.html` and `reports/<patch>.json` are git-ignored: the report of `profiles/<patch>/` at 5,000 iterations
and 4 threads, the page and the `SimProfileReport` record, each from a `simfell` run of `tools/write-reports.sh <patch>`.
The Reports workflow (`.github/workflows/reports.yml`) runs it for each folder of `profiles/` and deploys the
repository's GitHub Pages site, https://simfelldev.github.io/SimFell/reports/, with GitHub's Pages actions on a push to
`main` with a change to `profiles/`, to a project of the CLI's build, to `tools/write-reports.sh`, to
`tools/reports-index.cs` or to the workflow's file. The Reports and Release workflows run in `SimFellDev/SimFell` alone,
and every job of theirs in a fork is skipped. `tools/reports-index.cs` references FellowshipSim.Engine, checks each
report's rows against its `profiles/` folder's file names, and writes the site's folder: a copy of each report's page, the landing
page `reports/index.html`, and a root `index.html` leading to `reports/`. The landing page has the features page's
header, type, colours and widths in its own `<style>` (`src/FellowshipSim.Web/wwwroot/features/index.html`): links to
the app, the features page, `docs/SIMULATING.md`, the issues and the repository, a welcome text, and the reports by
patch, newest first. Each report has its name as a heading and one link, and the link's text, iterations and day come
from the report's record: its `Patch`, its rows' heroes, `SimProfileReportHead.Of` (the fight and the iterations every
row has) and `CreatedAt`. Every link to a report is relative, since the site is under `/SimFell/`.
