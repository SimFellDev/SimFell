# Architecture

## Projects

| Project | Contents |
| --- | --- |
| `FellowshipSim.Core` | the simulation, heroes, gear, dungeons, action lists (`APL/`) and `.simc` characters (`Import/`). No reference to logs or replays |
| `FellowshipSim.Core.Generators` | build-time source generator of `Catalog`'s class lists, and analyzers |
| `FellowshipSim.Codex.Generators` | generators of the committed game data classes ([Adding a hero](ADDING_A_HERO.md#where-game-values-come-from)) |
| `FellowshipSim.Logs` | the FellowshipLogs client, and the data folder's fights and reviews. No reference to the engine |
| `FellowshipSim.Engine` | `ISimEngine` and `LocalSimEngine`, `SimProfile`, the gear rankings (`Ranking/`), exact replay and free dice (`Replay/`), the job queue (`Jobs/`) and the `.simc` language (`Simc/`) |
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
- `Core/Overrides` has the game values one sim replaces, `EngineOverrides`. The hero has them before its abilities are
  built, and each ability reads its own in its base values, so talents and gear apply after them.
- A hero with overrides has a `FightGuard`. It counts the rolls, events, casts and resource changes of one instant and checks
  the stack at each, reads the clock once in 1,024 of them, and stops a fight that has no end or takes over 10 seconds, 60 in
  the browser app. A hero with none has no guard.
- An action list is parsed with Superpower. A traced program (`AplProgram.BindTraced`) keeps each decision for the APL
  Debugger, and its fight has the same casts as an untraced one.

## Engine boundary

- `ISimEngine` is every call a frontend makes. Every argument and result round-trips through JSON
  (`SimEngineContractTests`).
- A sim's job is its profile text alone. The Sim page writes every option into it, and the CLI adds lines at its end.
- Everything a replay needs to read a log is in `Replay/`, and none of it is in Core.
- Hosts that run fights in-process copy the engine server's runtime options (`CallCountingDelayMs=0`, server GC, no
  concurrent GC). Without them fights take about 2.5 times as long.

## Gear rankings

`Ranking/` in FellowshipSim.Engine has the three rankings of [Sim a profile](SIMULATING.md#gear-rankings). Each run
takes an `ISimEngine`, a profile and its settings, and has no UI type. The Sim page and the CLI call the same run:

| Run | Candidates |
| --- | --- |
| `DroptimizerRun` | `DropCandidates`: the drops of a `DungeonRun` (a league and a difficulty), from `RunDrops` and Core's `RunReward` |
| `BestInBagRun` | `BagCombinations.Distinct` of a `BagSelection`, or the picks of `StatScreen` for a bag above the candidate limit |
| `CustomizationRun` | `CustomizationCandidates` of each round |

A candidate is a `BuildChange` in Core, applied to a copy of the build. Every run starts from
`CharacterBuild.WearingWholeGear()`, because a relic, weapon or Legendary line with no gear piece is lost when a
candidate changes the gear.

`RankedBuild` has a run's `SavedRanking`, and `RankingView` its lines, groups, verdicts and texts. The Sim page's
result, the CLI's text and the HTML page (`RankingReportWriter`) read them there, so their numbers and wording are
equal.

### Stages

`ISimEngine.RankAsync` ranks the candidates of one `RankRequest`. `RankRun` has the stage logic for every engine, and
`RankSims` runs its batches of 100-fight chunks. `RankOptions` has the stages:

| Measure | Stage | Target error | Most fights | Most survivors |
| --- | --- | --- | --- | --- |
| DPS | 1 | 1% | 10,000 | 500 |
| | 2 | 0.2% | 20,000 | 40 |
| | 3 | 0.05% | 100,000 | |
| EHRPS | 1 | 1.5% | 2,000 | 500 |
| | 2 | 0.7% | 6,000 | 20 |
| | 3 | 0.4% | 20,000 | |
| HPS | 1 | 4% | 2,000 | 500 |
| | 2 | 2% | 6,000 | 15 |
| | 3 | 1% | 20,000 | |

- **Survivors.** A candidate stays when its mean plus its margin reaches the leader's mean less the leader's margin. The
  best of them stay, up to the most survivors. Droptimizer's stage 1 takes the base in place of the leader
  (`RankReach.Base`), so each possible gain has stage 2's error. The base is in every stage.
- **Equal rows.** A candidate ends at the first chunk, in the chunks' order, that reaches the target error or the most
  fights. Chunks after it are dropped, so a row is equal in every engine and at any thread count. Every candidate has
  the seeds of `SimSettings.FirstSeed`.
- **Ties.** `RankComparison` has the one rule: two rows tie when their difference is at most the root of the sum of
  their squared margins.
- **Errors by measure.** One fight's standard deviation is 5% of the mean for Rime's DPS, 22% for Helena's EHRPS and 61%
  for Sylvie's HPS, and the fights of an error grow with its square.

### Hosts

| Engine | Batches run on | Hosts |
| --- | --- | --- |
| `LocalSimEngine` | threads | the desktop app, the local app, the CLI, the engine server |
| `RemoteSimEngine` | the engine server (`POST rankings`, a stream of `RankStreamLine`) | the web app |
| `WorkerSimEngine` | web workers | the browser app |

- `CandidateLimits` has each host's most candidates by measure: the candidates of 10 minutes in stage 1 at 8 threads or
  workers, for Rime (DPS), Helena (EHRPS) and Sylvie (HPS). The [benchmarks](../benchmarks/README.md#rankings) measure
  them. The HPS limits are from Sylvie's fights of 900 a candidate and 1,870 a second.
- `ExpectedFights` and `CandidateLimits.Minutes` give the cards' expected time. `MeasuredFights` has each hero's
  standard deviation by fight length and its fights a second, against one enemy.

### Modifiers

- `GearCapacity` in Core (`Customization/`) has the modifier slots of the worn gear, by slot kind, rarity and item
  level, and the weapon and necklace attunement trees. An empty gear slot counts as a Regal piece at item level 315. A
  build with no gear lines has 6 armor pieces, as with one Legendary worn. `GearFit` checks a set of modifiers against
  it, and `BuildModifiers` has a build's modifiers and `ToFit`. The hero panel's limits read the same types.
- `ModifierValues` measures the build less one of each modifier worn, and the build plus one of each other modifier, in
  one stage: at 0.2% for DPS, 0.7% for EHRPS and 1.5% for HPS. The errors are near the difference between two modifiers.
  It runs when a candidate changes the capacity, and in each round of `CustomizationRun`.
- A change of capacity adds at most the slots it gains, so a row has no gain from slots the player left empty.

### Droptimizer's rewards

`RunRewards.g.cs` has the game's reward tables: item levels, rarity weights, gear rolls and the difficulties of each
dungeon. `ExpectedGains` works out a dungeon's two numbers over the Low and the High rolls:

- The expected gain is the mean of the items' gains, by the rolls' number and the rarities' weight. A ring or a relic
  counts once, with its better slot. A gain within its margin is 0, since the positive half of the noise would otherwise
  be a gain.
- The chance of a gain in a run is `1 - (1 - low)^lowRolls * (1 - high)^highRolls`.

### Best in bag

- `CombinationKey` merges combinations with equal stats, capacity, weapon, relics, Legendary and, where a sim reads it,
  armor. `BagCombinations` goes kind by kind and merges the partial totals, so its memory follows the distinct totals. A
  candidate is 16 bytes: 4 bits for the option of each slot, and the number of its combinations.
- `StatScreen` runs in the fights the candidate limit has in stage 1. A quarter of them is a sample of 100 fights a
  candidate, with the lowest and highest of each stat and every combination of weapon, relics and Legendary.
- `StatFit` is a quadratic in the stat totals, with a constant and a linear part for each combination of weapon, relics
  and Legendary. Its ridge is the one with the lowest held-out error. Its error is that held-out deviation less the
  sims' noise, and at least the noise in the fit.
- The picks are the candidates within 4 errors of the best fit, best first, up to the rest of the fights. Up to half as
  many picks as the sample has are simmed as checks. When they differ from the fit by more than its error, a second fit
  has them too.
- `ScreenedBag` enumerates, samples and picks, one call each. In the browser app each call runs on a web worker of its
  own, which ends with the call and frees its memory.
- `StatScreenTests` compares the picks with the full rankings in `Fixtures/check-bags`: they have the best candidate or
  a tie of it at a limit of a tenth of each bag. `CheckBagWriter` writes a fixture:
  `SIMFELL_WRITE_CHECK_BAG=rime-dungeon dotnet test tests/FellowshipSim.Tests -c Release --filter CheckBagWriter`.

### Customization optimizer

- A round ranks the 60 modifier swaps with the highest estimates, the best swap of each kind they lack, the moves of 1
  to 4 gem power bonuses that reach a color's next threshold, and every gem and protective enchant change. A swap's
  estimate is the added modifier's value less the removed one's.
- At most 5 candidates are in a round's last stage, because many changes tie near the end.
- Every round has equal seeds, so each applied change raises the build's mean and no build returns. The whole gain is
  from a sim with other seeds, without the chance that picked the changes.
- `TreeRerolls` marks a change as a weapon tree reroll when no choice of the tree's modifiers, kept through the change,
  leaves the others within the gear's slots of both builds.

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
