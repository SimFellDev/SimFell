# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

SimFell is a combat simulator for *Fellowship* (.NET 10, C# preview language version). It checks itself against
FellowshipLogs combat logs. The heroes are Rime, Ardeos, Gunde, Mara, Tariq, Elarion, Xavian, Meiko, Helena, Vigour,
Aeona and Sylvie.

Read the page of the code you change before you change it:

- `docs/ADDING_A_HERO.md`: the engine layout, the hook tables and the conventions for heroes, abilities, talents and gear
- `docs/ARCHITECTURE.md`: a section for each project, the data folder, the profiles and the reports
- `docs/CODEX_GENERATORS.md`: the members each Codex generator writes
- `docs/CONVENTIONS.md`: the exact rules and exceptions of the convention check
- `docs/REPLAY_ACCURACY.md`: the accuracy targets and the rules of evidence
- `docs/DEVELOPMENT.md`: setup, each app's run commands and the less common commands
- `docs/SIMULATING.md`, `docs/ACTION_LISTS.md`: use
- `CONTRIBUTING.md`, `AI_POLICY.md`: the rules of a contribution

## Commands

```
# the solution (the desktop app needs the maui workload)
dotnet build -c Release

# all tests (also replays every fight in data/fights and rewrites its review page), then one test class or method
dotnet test -c Release
dotnet test tests/FellowshipSim.Tests -c Release --filter "FullyQualifiedName~AplParserTests"

# the comment lint and the convention check (CI's checks); --update lowers the convention baseline after a removal
dotnet run tools/comments.cs -- check
dotnet run tools/conventions.cs -- check
dotnet run tools/conventions.cs -- check --update

# each convention site with its file and line (a rule's name or all)
dotnet run tools/conventions.cs -- count --sites all

# the Codex generators' files again: after a new datamine, a generator change, or a new or renamed partial class they
# write a half of. Then commit src/FellowshipSim.Core/Generated/Codex
tools/download-codex-export.sh
tools/regenerate-codex.sh

# the web app (http://simfell.dev.localhost:5000), the browser app and the desktop app on Windows
aspire run
dotnet run --project src/FellowshipSim.Web
dotnet run --project src/FellowshipSim.Desktop -c Release -f net10.0-windows10.0.19041.0

# a sim from the command line; two or more --profile options sim in turn into one result (--format html --output <file>)
dotnet run --project src/FellowshipSim.Cli -c Release -- --profile data/profiles/Rime/PROFILE.simc --iterations 1000 --threads 8

# a tank's or a healer's sim on a whole-fight file's dungeon, party and damage pattern; --print-profile writes the profile
dotnet run --project src/FellowshipSim.Cli -c Release -- --profile data/profiles/Xavian/PROFILE.simc --import-fight data/fights/<report>_fight<N>.raw.json --player <name> --iterations 100

# a patch's reports, reports/<patch>.html and reports/<patch>.json, from profiles/<patch>/
tools/write-reports.sh winter-reset

# one hero's current-patch fights from FellowshipLogs into data/fights (credentials from the environment or the simfell
# user secrets); --party downloads every party member's events, and --dungeon takes one dungeon's fights
dotnet run tools/fetch-fights.cs -- --hero Rime --count 15
dotnet run tools/fetch-fights.cs -- --hero Helena --count 5 --party --dungeon "Cithrel's Fall"

# one hero's accuracy over those fights, saved as data/accuracy/<Hero>/<label>.txt
ACCURACY_HERO=Rime ACCURACY_LABEL=baseline dotnet test tests/FellowshipSim.Tests -c Release --filter HeroAccuracyTests

# free dice over downloaded fights (FREEDICE_REVIEW=all or one review ID; FREEDICE_SEED, default 1)
FREEDICE_REVIEW=all FREEDICE_ITERATIONS=1000 dotnet test tests/FellowshipSim.Tests -c Release --filter FreeDice
```

The AppHost starts its projects from `bin/Debug`, so `aspire run` needs a Debug build. Tests are xUnit. Replay and
free-dice tests do nothing without fights in `data/fights`.

## Architecture

- **FellowshipSim.Core** is the simulation and has no reference to logs or replays. Every random outcome, each hit's
  damage and each logged periodic tick's time go through `IOutcomeSource`: dice in a sim, the log in an exact replay.
- **FellowshipSim.Engine** has `ISimEngine`, every call a frontend makes, and its in-process `LocalSimEngine`. Every
  argument and result round-trips through JSON. Everything a replay needs to read a log is in its `Replay/`.
- **FellowshipSim.Logs** is the FellowshipLogs client and the data folder's fights and reviews. It has no reference to
  the engine.
- **FellowshipSim.UI** has every page, component and style, and the app services. Its hosts are
  **FellowshipSim.Service** (the web app, with the engine in **FellowshipSim.EngineServer**), **FellowshipSim.Desktop**
  (.NET MAUI) and **FellowshipSim.Web** (Blazor WebAssembly, sims and replays on web workers).
- **FellowshipSim.Cli** is `simfell`. **FellowshipSim.Reports** writes the HTML report page.
  **FellowshipSim.LanguageServer** and `src/FellowshipSim.VsCode` have the `.simc` editor support.
- **FellowshipSim.ReportsService** is the saved reports' Lambda functions, and **FellowshipSim.ReportContracts** the
  types it shares with FellowshipSim.UI.
- **Catalog** (`Core/Catalog.cs`) has every hero, talent, augmentation, glyph, relic passive, legendary, weapon and
  dungeon affix from class lists a source generator writes at build time. A new class with its ID constant
  and a public parameterless constructor needs no registration.
- **Talents** attach to the hero in `Bind` through events and multiplier lists on `Hero` and `Ability`. Abilities never
  check for talents.
- **Generated game data** is committed in `src/FellowshipSim.Core/Generated/Codex/<generator>/`: read a class's game data
  half there, and change it through its generator. A record's tuning values are in its class's nested `Constants`. A
  hand-written member with a generated member's name is a build error (`CODEX...`).

Rules of the UI:

- Pages run in Interactive Server, BlazorWebView and WebAssembly, so no component uses `HttpContext` or static server
  rendering. Every link inside the app goes through `IAppViews`, since the desktop app has no router.
- Components reach the job queue only through `VisitorJobs`. A job's work outlives its circuit, so it captures
  singletons and values only.
- Every tooltip is the app's own: `data-tooltip="..."` for plain text, `Shared/Tooltip` for markup, and
  `Build/CodexTooltips` for a game entity. No element has a `title` (`TooltipTests`).
- Each component has its styles in `X.razor.css` beside `X.razor`. `wwwroot/css/app.css` has colours, fonts and element
  defaults; `wwwroot/css/design-system.css` has classes several components share.
- After a change to `SimReportData`'s records, run `SimReportTypesTests` with `SIMFELL_WRITE_REPORT_TYPES=1`: it writes
  `client/src/simReport.ts` of FellowshipSim.Reports.

`data/` is local and not committed. `profiles/<patch>/<patch>_<hero>.simc` is committed, and `reports/` is git-ignored.

## Conventions

`docs/CONVENTIONS.md` has the exact rules and exceptions of the conventions the build and `tools/conventions.cs` check.

- One class per file, named after the class.
- Code has no comments. CI fails a file with a comment.
- Hand-written game values are public constants at the top of the class. Nothing reads game data at runtime. A hero
  mechanic's source (tooltip text, game data record, or combat logs with their fights) is in the hero's
  `Heroes/<Hero>/NOTES.md`, and a value no log has confirmed is under its `Unverified` heading. The source of an engine,
  replay, UI or tooling decision is in the commit message of its change.
- A test checks a game data value as a number, never as a generated constant. The value's game data source is in the
  test's name or in `NOTES.md`.
- Combat log IDs are game IDs plus an offset: effects + 1,000,000, talents + 2,000,000, traits + 3,000,000
  (`Domain/LogIds.cs`). Logs match blessings by name.
- A local uses `var`, with one declarator, and a numeric literal has the local's type (`0.0`, `0f`, `0L`).
- A numeric literal other than `0` and `1` is a named constant, outside tests. So is a string literal that code compares,
  keys a lookup with, writes or reads as a JSON name, names a file, route or environment variable with, or repeats three
  times in a file. Floating-point comparison tolerances are in `Tolerance`.
- A declared name has three or more letters, or is a two-letter row of `tools/conventions-words.tsv`. A local's name
  has no final digit. A `for` counter, a lambda's parameter and a type parameter are outside the rule.
- A named `readonly record struct` or record replaces each tuple and anonymous type.
- Engine work keys every lookup, set and list by an enum, a typed ID, a record or the object's own handle (`AuraDef`,
  `TallyName`, `ProcKey`). A string is a runtime value at the edge: profile and action-list text, JSON, a combat log and
  UI display. The parser, binder or importer resolves each name to its handle once. A file of Core or Engine
  with string keys at the edge has a row in `tools/conventions-edge.tsv`.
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
