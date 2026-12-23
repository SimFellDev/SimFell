# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

SimFell is a combat simulator for *Fellowship* (.NET 10, C# preview language version). It checks itself against
FellowshipLogs combat logs. The heroes are Rime, Ardeos, Gunde, Mara, Tariq, Elarion, Xavian, Meiko, Helena, Vigour, Aeona and Sylvie. `docs/DEVELOPMENT.md` has setup, `docs/SIMULATING.md` and `docs/ACTION_LISTS.md` have use, and `CONTRIBUTING.md` and `AI_POLICY.md` have the rules of a contribution. `docs/ADDING_A_HERO.md` has the engine
layout, the hook tables and the conventions for heroes, abilities, talents and gear. Read it before adding or changing
game content.

## Commands

```
# the Codex generators' files again, from the Codex's data export in codex-export/ (git-ignored): after a new datamine, a
# generator change, or a new or renamed partial class they write a half of. Then commit src/FellowshipSim.Core/Generated/Codex
tools/download-codex-export.sh
tools/regenerate-codex.sh

# the comment lint (CI's check), then the baseline tools/comment-baseline.tsv lowered after comments are deleted
dotnet run tools/comments.cs -- check
dotnet run tools/comments.cs -- check --update

# the convention check (CI's check): every rule at zero sites, as tools/convention-baseline.tsv has no row; then the
# baseline lowered after sites are removed (it adds no row)
dotnet run tools/conventions.cs -- check
dotnet run tools/conventions.cs -- check --update

# each convention rule's sites by project, and each site with its file and line (a rule's name or all); --root counts
# another tree
dotnet run tools/conventions.cs -- count --sites all

# a first baseline of every site, with tools/convention-baseline.tsv deleted
dotnet run tools/conventions.cs -- baseline

# the solution (the desktop app needs the maui workload)
dotnet build -c Release

# the web app: engine and FellowshipSim.Service (http://simfell.dev.localhost:5000)
aspire run

# the browser app (a static site; sims and replays on the visitor's web workers)
dotnet run --project src/FellowshipSim.Web

# the browser app as the site has it: a publish, then the runtime's files as one bundle (the Release workflow's steps)
dotnet publish src/FellowshipSim.Web -c Release -p:RunAOTCompilation=true -o publish
dotnet run tools/bundle-browser-app.cs -- publish/wwwroot

# the desktop app on Windows
dotnet run --project src/FellowshipSim.Desktop -c Release -f net10.0-windows10.0.19041.0

# a sim from the command line
dotnet run --project src/FellowshipSim.Cli -c Release -- --profile data/profiles/Rime/PROFILE.simc --iterations 1000 --threads 8

# a tank's or a healer's sim on a whole-fight file's dungeon, party and damage pattern; --print-profile writes the profile
dotnet run --project src/FellowshipSim.Cli -c Release -- --profile data/profiles/Xavian/PROFILE.simc --import-fight data/fights/<report>_fight<N>.raw.json --player <name> --iterations 100

# two or more --profile options sim in turn into one result, as text, JSON or an HTML page (profiles/winter-reset has a profile of each hero)
dotnet run --project src/FellowshipSim.Cli -c Release -- --profile profiles/winter-reset/winter-reset_rime.simc --profile profiles/winter-reset/winter-reset_xavian.simc --dungeon Default --iterations 1000 --threads 4 --format html --output winter-reset.html

# a patch's reports, reports/<patch>.html and reports/<patch>.json (git-ignored; the Reports workflow writes them for the site), from profiles/<patch>/ at 5,000 iterations and 4 threads
tools/write-reports.sh winter-reset

# the reports site's folder as the Reports workflow deploys it: each report's page, the landing page and the root page
dotnet run tools/reports-index.cs -- site

# all tests (also replays every fight in data/fights and rewrites its review page)
dotnet test -c Release

# one test class or method
dotnet test tests/FellowshipSim.Tests -c Release --filter "FullyQualifiedName~AplParserTests"

# one hero's current-patch fights from FellowshipLogs into data/fights (credentials from the environment or the simfell user secrets)
dotnet run tools/fetch-fights.cs -- --hero Rime --count 15

# the same fights as party downloads (every party member's events, data/fights/<report>_fight<N>.raw.json), or one dungeon's
dotnet run tools/fetch-fights.cs -- --hero Helena --count 5 --party
dotnet run tools/fetch-fights.cs -- --hero Helena --count 5 --party --dungeon "Cithrel's Fall"

# one hero's accuracy over those fights, saved as data/accuracy/<Hero>/<label>.txt (docs/REPLAY_ACCURACY.md)
ACCURACY_HERO=Rime ACCURACY_LABEL=baseline dotnet test tests/FellowshipSim.Tests -c Release --filter HeroAccuracyTests

# one browser worker's memory and time in Node, from an AOT publish (benchmarks/README.md)
node benchmarks/wasm/worker-memory.mjs publish sim:1000 review:data/fights/<fight>_p<player>.raw.json:<player>

# every static constructor on the browser app's Debug runtime in headless Chrome (docs/DEVELOPMENT.md, Tests)
dotnet build src/FellowshipSim.Web -c Debug
node tests/wasm/static-constructors.mjs src/FellowshipSim.Web/bin/Debug/net10.0

# free dice over downloaded fights (FREEDICE_REVIEW=all or one review ID; FREEDICE_SEED, default 1)
FREEDICE_REVIEW=all FREEDICE_ITERATIONS=1000 dotnet test tests/FellowshipSim.Tests -c Release --filter FreeDice
```

The AppHost starts its projects from `bin/Debug`, so `aspire run` or `dotnet run --project src/FellowshipSim.AppHost`
needs a Debug build.

Tests are xUnit. Replay and free-dice tests do nothing without fights in `data/fights` (downloaded through the web app
or the desktop app).

## Architecture

- **FellowshipSim.Core** is the simulation and has no reference to logs or replays. `Engine/SimulationKernel` is the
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
- **Catalog** (`Core/Catalog.cs`) finds heroes, talents, traits, blessings, sets, legendaries, weapons and dungeon
  affixes by reflection over their ID constants. A new class with its ID constant and a parameterless constructor needs no
  registration.
- **Talents** attach to the hero in `Bind` through events and multiplier lists on `Hero` and `Ability`. Abilities never
  check for talents.
- **APL** (`Core/APL`) is a simc-style action-list grammar parsed with Superpower, plus a formatter.
  `AplProgram.TryAct` runs each decision with an `IAplDecisionTrace` struct: `NoDecisionTrace` in a sim, and
  `LoggedDecisionTrace` in a program from `AplProgram.BindTraced`. That program's `APL/Debugging/AplDecisionLog` keeps
  each decision's hero, enemies, steps and the values of each expression (`AplProbe`). `MonteCarloSimulator.TraceFight`
  fights one fight of a run with such a program (`AplFightTrace`); its casts are `RollFight`'s for every hero
  (`AplFightTraceTests`).
- **FellowshipSim.Engine** is a class library. `ISimEngine` is every call a frontend makes: heroes, action-list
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
- **FellowshipSim.Reports** writes the HTML page of a `SimProfileReport` (`SimProfileReportWriter`, ADR 0391): the bar
  charts and the table in C#, and each profile's sim report in Vue and TypeScript from `client/`, with its
  `SimReportData` as JSON in the page. Its build runs `client/`'s npm build and embeds `dist/report.js` and
  `dist/report.css`, and writes the app's bundle to FellowshipSim.UI's `wwwroot/lib/report` for `Jobs/SimJobResult`. `client/src/simReport.ts` is `SimReportData`'s records as TypeScript: after a change to them, run
  `SimReportTypesTests` with `SIMFELL_WRITE_REPORT_TYPES=1`. `npm test` in `client/` runs the client's tests.
- **FellowshipSim.EngineServer** is `LocalSimEngine` over HTTP. A sim streams NDJSON (`SimStreamLine`). Every request
  needs the bearer `EngineKey`; AppHost generates it per run and gives it to FellowshipSim.Service alone.
- **FellowshipSim.UI** (Razor class library) has every page, component and style, and the app services: `ReplayLibrary`
  access, FellowshipLogs settings and report lookup, saved action lists (`ActionListStore`), finished sims
  (`SimResultLibrary`), each visitor's reviews (`VisitorReviews`), review jobs and the job queue. Every job has an owner,
  and `SimJobQueue` lists, reads, cancels and removes a job for its owner alone; components reach the queue only through
  `VisitorJobs`, the queue as one `Visitor` sees it. A web visitor is one browser (a cookie, `VisitorIdentity` in the
  Service), and their files are under `visitors/<id>/` in the `IBlobStore` (`DiskBlobStore` in the data folder). The
  desktop user is `Visitor.DataFolderOwner`: their files are directly in the data folder (`results/`, `apls/`, every
  review), and only they save FellowshipLogs credentials. A web visitor reads the shared `data/apls` lists without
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
  `title` (`TooltipTests`). A game entity's tooltip is codex.fellowshipanalyzer.com's card (ADR 0417): the element has
  `Build/CodexTooltips`' attributes, the card's address and its request from FellowshipAnalyzer.Codex.SDK's request
  records (an ability's with the build's total stats, and its talents and legendary power in `ChangedBy`), and `wwwroot/tooltip` fetches the card with a `QUERY` and paints
  it in the same bubble. The APL Debugger (`Debugger/`) is out of the menu: one fight from
  `ISimEngine.TraceFightAsync`, stepped decision by decision. A sim result's Replay in debugger opens the sim's typical
  fight, and the APL Editor's Debug opens its action list with a build and the Modes tab's fight cards (`Pages/FightCards`)
  on its own `SimPageState`; both go through `AplDebuggerState` and `IAppViews.ShowDebugger` (the web app's
  `/apl-debugger`, the desktop app's debugger tab).
- **FellowshipSim.Service** is the web app: a Blazor Web App (Interactive Server) hosting FellowshipSim.UI. Its
  `RemoteSimEngine` calls the engine server. It serves a review's files at `/reviews` to the visitor who ran it alone.
  Its FellowshipLogs credentials come from the host's environment, the `simfell` user secrets in development, or the
  repository's git-ignored `settings.json`, which the desktop, web and browser apps' builds copy in. No page takes or saves
  them. A user signs in instead (`LogsSignIn`, OAuth with PKCE against SimFell's public client in
  `FellowshipLogsSignIn`): the host's `ISignInLauncher` runs it (the browser app's page goes to FellowshipLogs and back to
  `/signin`; the desktop and local apps' `LoopbackSignInLauncher` catches the way back on 127.0.0.1:47213), the token
  sits in the data folder's `signin.json`, and a signed-in user's requests go first and spend their own points.
- **FellowshipSim.Desktop** is a .NET MAUI Blazor Hybrid app (`net10.0-windows10.0.19041.0`, `net10.0-maccatalyst`)
  hosting FellowshipSim.UI, with `LocalSimEngine` in-process and the data folder in local application data. Review
  pages come from a WebView2 virtual host on Windows and a URL scheme handler on Mac Catalyst.
- **FellowshipSim.Web** is the browser app: Blazor WebAssembly hosting FellowshipSim.UI as a static site (published to
  simfelldev.github.io by the Release workflow's web app job), its one visitor `Visitor.DataFolderOwner`. `WorkerSimEngine` runs
  sims and replays on web workers (`wwwroot/sim/`), each a .NET runtime of its own calling `SimWorker`'s `[JSExport]`
  methods: a sim's chunks (`SimChunks`, `MonteCarloSimulator.RunChunk`) spread over them and combine to the same result
  as `LocalSimEngine`'s. A replay downloads its fight and replays it on a worker (`WorkerFightReviewer`, the
  browser's `IFightReviewer`), so no fight sits in the page. A runtime's memory never shrinks, so a worker that replayed a
  fight stops once its calls are done (`simPool.js`), and the review comes back as bytes (`ReviewReply.ToBytes`). A kept
  fight comes in a call of its own (`SimWorker.HoldFight`), and the script's build empties its `RawFightHolder`, so the
  replay runs without the raw fight. The data folder is in the runtime's in-memory file system,
  copied to IndexedDB (`BrowserDataFolder`). A signed-in user's sims are also saved to the reports service on AWS
  (`OnlineReports` in FellowshipSim.UI, `deploy/aws`, ADR 0418) and open for anyone at `/report/{id}` (`Pages/SimReport`); a
  build without the service's addresses (`BuildMetadata`) saves none. `index.html` has the loading page and `wwwroot/splash.js` starts Blazor from
  it (plain HTML and script, with no file of the build): a start that fails shows a dialog with Reload and Reset cache,
  the error's text closed under them. Reset cache downloads every file of the app again and leaves the data folder. A
  file the page names missing from the site is a new version: the dialog's one button, Install update, is Reset cache. The site has the
  runtime's files (the assemblies, the native runtime, the ICU data) as one bundle, `_framework/simfell.<SHA-256>.tar.gz`,
  from `tools/bundle-browser-app.cs` in the Release workflow, named in `index.html`'s `simfell-bundle` meta.
  `wwwroot/bundle.js` downloads it, checks its hash and unpacks it for the page's runtime and each worker's
  (`loadBootResource`); a worker takes the browser's copy. With the meta empty (the dev server, a plain publish) the
  runtime downloads each file itself.
- **FellowshipSim.ReportsService** is the reports service's two Lambda functions as one Native AOT program (ADR 0418):
  `ReportsFunction` saves, lists, edits and deletes a user's reports (`DynamoReportIndex`, `S3ReportStore`), and
  `SwitchFunction` switches the service off and on. `tools/build-reports-service.sh` builds it with Docker. Its JSON types are
  in `ServiceJson`, since native code has no reflection serializer. **FellowshipSim.ReportContracts** has the types it shares
  with FellowshipSim.UI.
- **FellowshipSim.Cli** is `simfell`: one `LocalSimEngine.SimulateAsync` of a `.simc` profile, result on stdout,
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
- **FellowshipSim.LanguageServer** is the language server of `.simc` files over stdio, for the VS Code extension in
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
- **FellowshipSim.Logs** is the FellowshipLogs client and the data folder's fights and reviews. It has no reference to
  the engine.
- Every Codex generated class is committed in `src/FellowshipSim.Core/Generated/Codex/<generator>/` (`Ability/`,
  `Talent/`...), and `FellowshipSim.Core`'s build compiles it, so a build needs no export: read a class's game data half
  there. `tools/regenerate-codex.sh` runs the generators over the Codex's data export in `codex-export/` (git-ignored, from
  `tools/download-codex-export.sh`; a build with `RegenerateCodex=true`) and writes the folder again with
  `codex-export.sha256`, the export's hash. CI regenerates from that export and fails when the folder changes
  (`tools/check-codex-generated.sh`), and gives a warning for a newer export. Tests check game data values as numbers, never
  as generated constants. A record's tuning values are in its class's nested `Constants`, each named after its tuning
  key's segments in Pascal case (`Constants.MaxCharges`, `Constants.EnergyGainProcAgilityCoefficient`). A key's first
  segment naming the record's own hero is dropped, and one naming another hero is that hero's name (`Firemage` is
  `Ardeos`); `HeroSegments` has the internal names from the heroes' portraits. A hand-written member with a generated
  field's name or `Constants` is a build error (CODEX009 and the like), and so is a hand-written constant with a
  `Constants` member's name (CODEX039). `FellowshipSim.Codex.Generators` writes each creature's `<Name>GameCreature` class from it, with the constants
`STRENGTH`, `AGILITY`, `INTELLECT`, `ARMOR` and `RESIST`, and the static `Passives`, `PassiveAbilities`, `FoundIn` and
`Abilities` (a `CreatureAbilitySlot` for each ability the record's `abilities[]` names: timers, priority, activation, target
rule, `Hits` and `Applies`), and the `CreatureTag` enum of the target rules' tags (`Generated/Codex/Creature/CreatureTag.g.cs`,
with a member for each tag; `CithrelGameCreature.g.cs` and `WarlordBroggGameCreature.g.cs` name their target rules' tags by
it); a member of a hand-written half with a
generated member's name is CODEX052. Its
`GameSettingsGenerator` writes `EffectCalculationPresets`, `ThreatSettings`, `AiGlobals`, `PartyScaling`,
`DungeonModifierScales` and `DifficultyScaling.Levels` from `settings.json` (CODEX058 for a hand-written member with a generated
member's name). Its `DefensiveGenerator` writes `GameDefensives.ByAbility`, an `AbilityDefense` for each ability with a
cooldown and a hero's beneficial effects that lower incoming damage or absorb it (ADR 0411). Its `DungeonGenerator`
  writes a `partial` `<Name>GameDungeon` class for each dungeon record, with or without a hand-written half for the
  dungeon's mechanics: `DungeonId`, `DungeonName`, the record's fields as `Dungeon<Field>` (`DungeonLevelType`,
  `DungeonQualifierTime`, `DungeonDifficulties`...), the tuning values, `DungeonPlacements` with each creature by its
  `<Name>GameCreature` class's `ID` and a factory `() => new <Name>GameCreature()`, and the `GameDungeon` overrides. `GameDungeon.All` and `GameDungeon.ById` have every
  dungeon. Its `LegendaryGenerator` writes the game data's half of each `partial` legendary class
  named after a legendary power: `PowerId`, the item IDs, the tuning values and the `Legendary` overrides. `Catalog` reads
  a legendary's hero and items from an instance. Its `AbilityGenerator` writes the game data's half of each `partial`
  ability class in `Heroes/<Hero>` named after an ability record of that hero: `AbilityId`, `AbilityName`, the record's
  fields as `Ability<Field>` (`AbilityCategory`, `AbilityCooldown`, `AbilityCastTime`...) and the tuning values. A
  class with `[Ability(<id>)]` has the record of that ID. A record with `replaces`, `subcastOf` or `triggeredBy` has
  that ability's class as its base class, and its half has `AbilityId` and the values that differ from the base
  ability's (`StealthBackstab`). Its `TalentGenerator` writes the game data's half of each `partial` talent class in `Heroes/<Hero>` named after a talent
  of that hero's talent slots: `TalentId`, `TalentName`, the record's fields as `Talent<Field>` (`TalentCooldown`,
  `TalentDuration`, `TalentRadius`...) and the tuning values. `Catalog` reads a talent's ID from an instance. Its
  `AugmentationGenerator` writes the game data's half of each `partial` aspect, sigil and protective enchant class named
  after a record of its type: `<Type>Id`, `<Type>Name`, the record's fields as `<Type><Field>` (`SigilMaxRank`,
  `AspectProcsPerMinute`, `ProtectiveEnchantDuration`...), the tuning values, and each rank run as a `double[]` named
  after its key and `ByRank`. `Catalog` reads an augmentation's ID from an instance. Its `GlyphGenerator` writes the game
  data's half of each `partial` glyph class named after a glyph record: `GlyphId`, `GlyphName`, `GlyphMaxRank`,
  `GlyphAbilityRank` and the tuning values, each a constant when it is the same at every rank and otherwise a `double[]`
  named after its key and `ByRank`. `Catalog` reads a glyph's ID and name from an instance. Its `WeaponGenerator` writes the
  game data's half of each `partial` weapon ability class in `Customization/WeaponAbilities` named after a weapon power:
  `WeaponPowerId`, `WeaponPowerName`, `AbilityId` and `AbilityName` of the ability the power grants under its name, that
  ability's fields as `Ability<Field>`, and the power's tuning values. It writes `WeaponPowerId`, `WeaponPowerName` and
  `WeaponPowerAbilityId` for each `partial` weapon class named after a weapon power or an item granting one. `Catalog`
  reads a weapon's `WeaponAbilityId` from an instance. Its `RelicPassiveGenerator` writes the game data's half of each
  `partial` relic passive class named after a relic passive record: `RelicPassiveId`, `RelicPassiveName`, the record's
  fields as `RelicPassive<Field>` (`RelicPassiveCooldown`, `RelicPassiveProcsPerMinute`), the tuning values, each
  granting item's `RelicItemId` and `RelicItemName`, and `RelicPassiveItems`. `Catalog` reads a relic passive's ID and
  items from an instance. Its `DungeonAffixGenerator` writes the game data's half of each `partial` dungeon affix class
  in `Dungeons/Affixes` named after a dungeon affix record: `AffixId`, `AffixName`, `AffixIcon`, `AffixDescription` (without
  its markup) with the `DungeonAffix` overrides `Icon` and `Description`, `AffixAbilityId`, the cast and
  cooldowns of the affix creature's abilities (`DetonateCastTime`, `DetonateInterruptCooldown`...), each effect's
  `<Effect>EffectId`, duration, stacks and modifiers, and the abilities' tuning values. A dungeon's `affixes=` names the
  affixes a dungeon fight runs (`AffixRun`). Its `HeroGenerator` writes the game data's half of each `partial` hero class in `Heroes/<Hero>`
  named after a hero record: `HeroId`, `HeroName`, the record's fields as `Hero<Field>` (`HeroTitle`, `HeroMainStat`,
  `HeroRole`...), its base attributes as `Hero<Attribute>` (`HeroBalancingDamageAura`, `HeroMaxResources`,
  `HeroMaxMana`...), the tuning values the hero owns, `HeroTalentTree`, `HeroWeapons` and `HeroRecord` (`Hero.Record`, a `GameHeroRecord`:
role, main stat, base health, Stamina multiplier, dodge, parry and block chances, threat and incoming damage
multipliers). `GameHeroData.Heroes` has the `GameHeroRecord` of every hero record, and `GameHeroData.ByName` finds one.
Every icon and texture field
  is its texture's full size image URL (`https://cdn.codex.fellowshipanalyzer.com/ui/<name>_full.webp`): `AbilityIcon`,
  `TalentIcon`, `<Type>Icon`, `GlyphIcon`, a legendary's `PowerIcon` and `<Slot>ItemIcon`, a weapon's `WeaponPowerIcon`
  and `WeaponPowerAbilityIcon`, `RelicPassiveIcon` and each `RelicItem`'s `Icon`, `HeroPortrait`, `HeroRoleIcon`,
  `DungeonIcon`, `DungeonBackground` and `AffixIcon`. `Talent`, `Augmentation`, `Glyph`, `Legendary` and `Weapon` have their icon in
  `Icon`. Its `ItemGenerator` writes `GameGearData`: each hero's gear items with their stats untempered at the drop item
  level, their most tempers, the Stamina a temper adds, their dungeons, weapon ability and icon URL, and each gear kind's
  empty slot icon. `GameIcons` and `GameHeroData` (`Core/Import`) have the icon URLs and hero data of the records with no
  class (talents, weapon abilities, legendary powers, relic items, and the main stats, talent trees and weapons of the
  heroes), and the tables over every record from `GameIconGenerator`, `LegendaryGenerator` and `WeaponGenerator`:
  abilities and effects (a sim report's damage sources and auras), icons by name, gems, stat enchants, portraits,
  legendary items, weapon heroes and names, and highest ranks.
- Each component has its styles in `X.razor.css` beside `X.razor`. `wwwroot/css/app.css` in FellowshipSim.UI has
  colours, fonts and element defaults; `wwwroot/css/design-system.css` has classes several components share.

The desktop app and the CLI run fights in-process, so they copy the engine server's runtime options: `CallCountingDelayMs=0`, server GC
on and concurrent GC off (Windows only on the desktop app, since Mac Catalyst has no server GC). Without them fights take
about 2.5 times as long.

`data/` is local and not committed: `fights/`, `scripts/`, `reviews/`, `results/`, `apls/`, `dungeons/`, `profiles/`, `settings.json`,
and for the web app `visitors/` and `keys/` (the visitor cookie keys).

`profiles/<patch>/<patch>_<hero>.simc` is committed: a profile of every `Catalog` hero for a patch, named after its file
(`profiles/winter-reset/winter-reset_rime.simc` is `rime="winter-reset_rime"`; `winter-reset` is the Winter Reset, 5.2.0). Each file has the character's lines
alone: stats, talents, traits, blessings and gear. `simfell` gives a profile with no `actions` line its hero's built-in
`Default` action list (`CliOptions.WithDefaultActionList`), `tools/write-reports.sh` passes `--dungeon Default`, and
`incoming_damage` is on by default, so a tank or a healer takes incoming damage (`ProfilesFolderTests`).

`reports/<patch>.html` and `reports/<patch>.json` are git-ignored: the report of `profiles/<patch>/` at 5,000 iterations
and 4 threads, the page and the `SimProfileReport` record, each from a `simfell` run of `tools/write-reports.sh <patch>`
(ADR 0392). The Reports workflow (`.github/workflows/reports.yml`) runs it for each folder of `profiles/` and deploys the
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

## Conventions

- One class per file, named after the class.
- Code has no comments. CI runs `dotnet run tools/comments.cs -- check` and fails when a file has more comment lines
  than `tools/comment-baseline.tsv` lists for it. The baseline only goes down: after a deletion,
  `dotnet run tools/comments.cs -- check --update` lowers it. The `/delete-comment` skill
  (`.claude/skills/delete-comment/SKILL.md`) has the steps of a deletion.
- Game values are public constants at the top of the class. Nothing reads game data at runtime. A hero mechanic's
  source (tooltip text, game data record, or combat logs with their fights) is in the hero's `Heroes/<Hero>/NOTES.md`,
  and a value no log has confirmed is under its `Unverified` heading. The source of an engine, replay, UI or tooling
  decision is in an ADR, `docs/adr/NNNN-<slug>.md`, and `docs/adr/README.md` indexes the ADRs.
- A test checks a game data value as a number. The value's game data source is in the test's name or in `NOTES.md`.
- Combat log IDs are game IDs plus an offset: effects + 1,000,000, talents + 2,000,000, traits + 3,000,000
  (`Domain/LogIds.cs`). Logs match blessings by name.
- Each hero's `Heroes/<Hero>/NOTES.md` lists the mechanics the combat logs showed for that hero.
- A local uses `var` wherever its initializer has the declared type, and a numeric literal has that type (`0.0`,
  `0f`, `0L`). A local declaration or a `for` header has one declarator; a `const` local is outside the rule. In a
  `.cs` file the build enforces `var`: `.editorconfig` has the three `csharp_style_var_*` rules at `error` for
  `[*.cs]`, and `Directory.Build.props` has `EnforceCodeStyleInBuild`. An explicit local type is error IDE0007 in every
  project and in every single-file script under the repository root. `tools/conventions.cs`'s `var` rule has the other
  forms: a local declaration or `for` header with two or more declarators, in any file; in a `.cs` file, a local
  declaration or `for` header with an `int`, `uint`, `long`, `ulong`, `float`, `double` or `decimal` type and a numeric
  literal of another type among its initializer's operands (through parentheses, a sign, a conditional's branches and
  `+`, `-`, `*`, `/` and `%`: `double duration = 12 + 3 * points`); and in a `.razor` file, a `foreach` with a type
  other than `var`, and a local declaration or `for` header with a type other than `var`, one declarator and an
  initializer. The `.razor` form has an exception: an initializer of `null`, `default`, target-typed `new()`, a
  collection expression, an array initializer, a lambda, an anonymous method or `stackalloc`, and a conditional or
  switch expression with such a branch.
- A numeric literal other than `0` and `1` is a named constant (`-1` is the literal `1`). The exceptions are a `2` or
  `0.5` that halves or doubles (either factor of `*`, the right side of `*=`, and a `2` as the divisor of `/` or the
  right side of `/=`, under a minus sign too), a named argument's value in an argument list (`count: 2`: an
  invocation's, an object creation's, a constructor initializer's, a base type's), an interpolation's alignment
  (`{value,8}`), an attribute's argument, an enum member's value, the initializer of a `const` field or local, of a
  `static readonly` field and of a static get-only property, a component parameter's value of one numeric literal in a
  `.razor` file (`<GameIcon Size="36" />`), and test data (the files under `tests/`). The value of a parameter of a
  component of another library, or declared on a base class outside the repository and the ASP.NET Core assemblies, is
  markup text. A lambda or local function in such an initializer is code. A string literal (UTF-8 `"..."u8`
  too) outside those initializers and test data is a named constant where code:
  - compares it: an operand of `==` or `!=`, a constant pattern or `case` label, and any argument or the receiver of
    `Equals`, `StartsWith`, `EndsWith`, `Contains`, `Compare` and `CompareOrdinal`;
  - keys a lookup with it: an indexer's argument, the first argument of `ContainsKey`, `TryGetValue`,
    `GetValueOrDefault`, `TryAdd`, `GetOrAdd`, `AddOrUpdate`, `Remove`, `TryRemove`, `GetProperty` and
    `TryGetProperty` and of an `Add` of two or more arguments, and the key of a collection initializer's
    `{ key, value }`;
  - writes a JSON property name: the first argument of `WriteString`, `WriteNumber`, `WriteBoolean`, `WriteNull`,
    `WriteStartObject`, `WriteStartArray`, `WritePropertyName` and `WriteBase64String`;
  - reads JSON text: the first argument of `ValueTextEquals` and `NameEquals`;
  - names a file, a folder or a search pattern: any argument of a method of `Path`, `File` or `Directory`, and of
    `new FileInfo(...)` and `new DirectoryInfo(...)`;
  - names a route (the first argument of a method named `Map...` and of `NavigateTo`) or an environment variable (the
    first argument of `Environment.GetEnvironmentVariable` and `Environment.SetEnvironmentVariable`);
  - repeats it: a word literal (letters, digits and underscores, a letter or underscore first) three or more times in
    its file, outside attributes, markup's C# and the forms above. A format string of one letter and up to two digits
    (`"N0"`, `"F3"`) is no word literal.

  Floating-point comparison tolerances are in `Tolerance`. The log
  strings the replay compares are enums (`LogAuraType`, `LogEventType`, `CommandKind`, `EnemyRemovalReason`). Each
  enum's text table (`LogAuraTypes`, `LogEventTypes`, `CommandKindText`, `EnemyRemovalReasonText`) has the log's string
  of each member, and the enum's converter reads the strings from it. `ReplayScriptBuilder` writes the kinds and reasons
  from `CommandKindText` and `EnemyRemovalReasonText`, and the aura and event types as the log's own text.
- A declared name has three or more letters, or two letters whose lower case is a row of
  `tools/conventions-words.tsv`: the name of a local, field, parameter, `out` or pattern designation, `foreach`,
  `catch` or query variable, type, delegate, method, local function, property, event, enum member or `using` alias. A
  name of one letter (`x`, `_x`) or of one letter and digits (`x1`, `H10`) is a site. So are a name that starts with one
  or two lower-case letters before an upper-case letter, those letters no row of the word list (`cvGap`), and the name
  of a local, designation, `foreach`, `catch` or query variable or local function ending in a digit (`raw2`). The
  exceptions are a `for` counter, a lambda's or anonymous method's parameter and a type parameter. A `for` counter is a
  variable of a `for` header that the `for`'s incrementors name, or a local of the same block that a `for`'s
  incrementors name. A row of the word list is a two-letter name, a tab and the reason the name is a word (`of`, `to`,
  `is`) or a term of the game data, the logs or .NET (`id`, `hp`, `ct`, `js`). The rule reads names of one and two
  letters, first segments and final digits: a three-letter name passes it (`ctx`, the name of a `SimulationContext`).
- A named `readonly record struct` or record replaces each tuple and anonymous type: a tuple type, a tuple expression,
  an anonymous object creation, `ValueTuple<...>`, `Tuple<...>`, `ValueTuple.Create`, `Tuple.Create` and
  `KeyValuePair.Create` (`System.Tuple.Create` too) and an `ItemN` member (`?.ItemN` too) are sites. The exceptions are a deconstruction's target and value
  (`var (first, second) = pair`) and a `foreach` deconstruction (`foreach (var (key, value) in table)`). A record
  in place of a tuple is nested in a class that uses it (`AuraSlots.LoggedAuraKey`) or has its own file named after
  it (`FightLevels`), and a single-file script's records are in the script's file. `FellowshipSim.Core.Generators` targets netstandard2.0, and netstandard2.0 has no
  `IsExternalInit` for a record's `init` accessors: a type in place of a tuple there is a `readonly struct` with a
  constructor (`CatalogGenerator.KindBase`).
- Engine work keys every lookup, set and list by a type the compiler checks: an enum (`GemValue`, `CreatureTag`), a
  `readonly record struct` ID (`AuraId`, `CooldownId`, `AuraSlots.LoggedAuraKey`), a record (`GameHeroRecord`), or a
  reference to the object itself (`AuraDef`, `Ability`, `DamageOverTime`, `EnemyTarget`) or to its handle (`AuraName`,
  `TallyName`, `ProcKey`). A string is a runtime value at the edge: the text of a `.simc` profile or action list, JSON,
  a combat log, and UI display. The parser, binder or importer resolves each name of a profile or action list to its
  typed handle once, at parse, bind or import time, and a name with no handle is a problem of its line. A
  `DungeonProfile` has its affixes' `DungeonAffix` objects from construction (`DungeonAffixes`), and a `FightOptions`
  its party members' `GameHeroRecord`s from the set of its `Party` (`PartyRecords`). A fight's tally rows are keyed by
  `TallyName`, one object per name. An `Ability`, an `AuraDef`, a `PartyMember`, an `IncomingHitKind` and an
  `EnemyGroup` have theirs from construction, an `Actor` from the first read after each set of its name, and a hit and
  its group have their caller's. Engine work tests an enemy's, a hit's or an ability's name by its `TallyName`. A proc roll is keyed by its `ProcKey`, a static field of its owner. A replay's names are the log's
  text: the replay resolves an unmatched logged hit's name when it deals the hit, and `HealthRecorder` resolves a logged
  incoming hit's name through `RecentTallyNames`, a cache of 64 recent name instances (ADR 0395).

  `tools/conventions.cs`'s `string-key` rule counts these sites in `src/FellowshipSim.Core/` and
  `src/FellowshipSim.Engine/`, outside the files of `tools/conventions-edge.tsv`:
  - `Dictionary`, `IReadOnlyDictionary`, `ConcurrentDictionary`, `IDictionary`, `FrozenDictionary`,
    `ImmutableDictionary`, `SortedDictionary`, `SortedList`, `OrderedDictionary`, `ReadOnlyDictionary` and `ILookup`
    with a `string` key;
  - `HashSet`, `List`, `IReadOnlyList`, `ISet`, `IReadOnlySet`, `FrozenSet`, `ImmutableHashSet`, `IList`,
    `ImmutableArray`, `IEnumerable`, `ICollection`, `IReadOnlyCollection`, `SortedSet`, `Queue`, `Stack`, `LinkedList`
    and `ImmutableList` of `string`, apart from a local `List<string>` of joined text (every read an `Add`, a `Count` or
    an argument of `string.Join` or `string.Concat`);
  - `Func<string, ...>` and each `StringComparer` name;
  - a `ToDictionary`, `ToHashSet`, `ToLookup`, `ToFrozenDictionary`, `ToFrozenSet`, `ToImmutableDictionary`,
    `ToImmutableHashSet`, `GroupBy`, `DistinctBy` or `CountBy` call with a key selector of a string (a literal, an
    interpolation, `nameof`, `ToString()`, `.Name`, `.Slug`, or the `.Key` of a source with a string key), or after a
    `Select` to one;
  - a `string[]` field, property or record parameter that a `Contains`, `IndexOf`, `Any`, `Exists` or `BinarySearch`
    call reads by its name or as a member (`this.names`).

  A row of `tools/conventions-edge.tsv` is the path of one file of Core or Engine with a `string-key` site, a tab and
  the reason its strings are the edge's (ADR 0395). `Domain/UnmodeledFeatureList.cs` is display text with its own row:
  the names of a hero's customizations the engine has no model of, listed in a replay's review.
- `dotnet run tools/conventions.cs -- check` is CI's check of the six rules of these conventions: the Comments job of
  `.github/workflows/tests.yml` runs it after the comment lint. It reads every `.cs` and `.razor` file `git ls-files`
  lists, outside `Generated/`, `obj/`, `bin/`, `node_modules/` and `.git/`. A `.razor` file's C# is its `@code` and
  `@functions`, and its markup's C#: `@(...)`, an implicit expression, an `@{ }` block, `@if`, `@for`, `@foreach` and
  the other statements, the value of an attribute named with `@`, and the value of a component parameter of a type
  other than `string`. A file with `#if` or `#elif` is parsed with no symbol, with each symbol of its conditions, and
  with all of them. The rules are `var`, `tuple`, `name`, `number`, `string-literal` and `string-key`, each with the
  exceptions above, and every exception is in the tool and in this text. The check fails on a file with more sites of a
  rule than `tools/convention-baseline.tsv` lists for it (0 for a file with no row), and on a row above its file's
  count. The baseline has no row, so a site in any file fails the check. A parse error, a missing baseline file, and a row of `tools/conventions-edge.tsv` that
  names no file of Core or Engine or exempts a file with no `string-key` site fail it too. `check --update` lowers
  rows and adds none (ADR 0397).
- The engine models one game patch, `GamePatch.Current` (`FellowshipSim.Logs/GamePatch.cs`): the day it went live and
  its combat-log format version (the report's `logVersion`). A log from an earlier day or with a lower `logVersion` is
  flagged as old patch on import and in the reviews, and still runs. When a patch changes a mechanic, the engine takes
  the new one and drops the old: no code, values or name conversions for earlier patches. A new patch moves
  `GamePatch.Current`.

## Remotes and pull requests

- `origin` is the fork, `Seriousnes/SimFell`. `upstream` is `SimFellDev/SimFell`, and `gh` defaults to it. Pass
  `--repo` on every `gh` call, because one PR number names a different PR in each repository.
- An upstream PR: `git push origin <branch>`, then
  `gh pr create --repo SimFellDev/SimFell --base main --head Seriousnes:<branch> --body-file <file>`.
- The fork's `main` can lag `upstream/main`, so a fork PR can list commits from outside its branch. Before writing
  a PR body, run `git fetch origin` and `git fetch upstream`, then read `git log <remote>/main..HEAD` for the PR's own
  base. The body covers the branch's subject alone. Tell the user about any unrelated commits the PR lists.

## Running things locally

- Benchmarks and long parallel sims run at 1, 2, 4 and 8 cores. An all-core 100,000-iteration run locked up this
  machine and crashed the terminal.
- When the user is running `dotnet watch`, save edits and leave building and testing to the user.
- `FellowshipSim.AppHost` and `FellowshipSim.Service` hold their `bin` folders while they run (MSB3021, MSB3027).
