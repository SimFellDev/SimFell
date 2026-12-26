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
- `FightSeeds` has each fight's seed. A run has a `RunSeed`: a new UUID, or the number or UUID the player gave. A fight's
  128-bit `FightSeed` is a one-to-one mix of the run's seed, the part of the run (`RunPart`), the round, the build and the
  fight's number, so no two fights of a run have equal seeds. The fight's length, its dungeon's variance, the party's
  dice and the hero's dice come from it alone. A run therefore repeats at any thread count, in any process and on web
  workers.
- `SimSettings.Seed` is the player's seed, empty by default. The engine sets `SimSettings.Seeds` once at the start of a run
  (`Seeded`), before the fights go to threads or workers. `SimResult.Seeds` has them, and the APL Debugger fights the
  typical fight again from them.
- Several profiles in one result are one run, and each is a build of it. A profile written before seeds were optional has a
  `seed=1` line the app wrote for every sim: between `iterations`, `target_error` or `threads` and `duration` or
  `length_variance`. `SimProfile.Parse` reads that one as an empty seed. The app now writes `seed=` above `iterations=`.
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
`RankSims` runs its batches of 50-fight chunks. `RankPlan` makes the stages of all three rankings.

**Independent fights.** Every fight of every build has its own seed, and a gain is the difference of two independent means.

- `FightSample` has a build's mean, variance and number of fights, and `SampleDifference` the difference of two with
  Welch's standard error and degrees of freedom. A margin is Student's t for them (`StudentT`), so few fights have a
  wider one.
- A chunk has each fight's DPS and, for a tank or a healer, its EHRPS or HPS (`RankChunk`).
- `RankStatisticsTests` ranks builds with known means. A gain's margin has the true gain in 95.0% of rows for fights with
  a normal spread, and in 93.7% for 50 to 100 fights with a skew of 1. The measured skews are 0.9 or less at so few
  fights.

**Focus.** `RankFocus` has the measure that ranks (`Measure`) and the survival measure the fights have beside DPS (`Survival`):
EHRPS for a tank, HPS for a healer, and none for a DPS hero or without incoming damage. `RankFocus.AllOf` has a hero's
focuses and `DefaultOf` the default, Balance for a tank and a healer.

- A `RankChunk` has each fight's DPS and survival value, and the damage taken. The survival values are `float`, for a
  small chunk in JSON. `FightScale` makes one value of the two for each focus, and `RankFights.SampleOf` the
  mean and the variance of that value, with the covariance of DPS and survival inside a fight.
- The balance score is `100 + 50 * (DPS / worn DPS - 1) + 50 * (HPS / worn HPS - 1)`. A tank's second part is
  `50 * (worn EHRPS - EHRPS) / worn DTPS`. The score is linear in a fight's two values, so its
  gain is a difference of two independent means like any measure's.
- The worn means are constants of the score. During a stage they are the worn gear's means over its first block, or over its
  fights before the stage. For a stage's end and the rows they are its means over all its fights at that point. Both are free
  of the order of arrival.
- `RankRow` has the focus's mean and margins, and the `MeasuredMean` of DPS and of survival. `RankingView.GainOf` has each
  one's gain. A `SavedRanking` without `Survival` is of its measure alone, as older ones are.

**Largest loss allowed.** `LossLimit` is the optional limit of the Balance focus, in `RankOptions` and, as a percent, in `SavedRanking`. A
ranking saved without one opens with no limit.

- `LossLimit.OverOf` has the one rule: a row is over when its DPS, HPS or EHRPS loss, in percent of the worn gear's own mean, is above the
  limit by more than the gain's margin. `RankRun.Rows` has the rows within the limit first, and `RankingView`, `RankingGroups` and
  `ExpectedGains` read the same rule.
- A stage's test compares the candidate's mean with the furthest mean the limit allows, the worn mean times `LossLimit.FurthestShareOf`, by
  `ClearErrors` standard errors of that difference. A candidate clearly over on one side leaves.
- The leader is the best of the worn gear and the candidates clearly within the limit on both sides. A candidate in doubt removes no
  other and stays.
- `ClearErrors` counts three tests of each candidate in each stage: clearly behind, clearly over on DPS and clearly over on the survival measure. A
  candidate over the limit has one possible error, clearly within. The 1% bound therefore holds for every kind of removal together. In
  `LossLimitTests` the best candidate just within the limit, among others just within and just over it, leaves in at most 0.1% of rankings.
- When a stage keeps fewer candidates than are left, half of the places are for the best ones with a measured loss within the limit.
  The others go to the best ones that are within it or in doubt, then to those over it. Candidates in doubt can score higher, and without the first half
  they could take every place and all prove to be over.
- `CustomizationRun` gives each round `LossLimit.After` of the steps before: the shares of the starting build's DPS and survival that the steps
  kept. The whole change is measured against the full limit.

**Three stages.** A ranking has at most three stages, and each has one precision for its focus: the 95% margin of a
candidate's gain against the worn gear. `RankPrecisions` has the one table of them. The precisions are equal for every hero,
number of candidates and fight length. Balance has the precisions of the role's survival measure, in points of the score:

| Stage | Name | DPS | EHRPS | HPS |
| --- | --- | --- | --- | --- |
| 1 | Low precision | 5% | 5% | 5% |
| 2 | Medium precision | 0.2% | 0.7% | 0.5% |
| 3 | High precision | 0.05% | 0.4% | 0.25% |

**Start.** The number of candidates sets the first stage. `RankPlan` compares the three plans, from Low, from Medium and from
High, and takes the one with the fewest expected fights: those of the candidates expected to stay, 0.3 times as
many again for the top-ups of a first stage above the least block, and 800 fights for the workers that wait at a stage's end.
Its inputs are the ranking, the focus, the number of candidates, and the standard deviation of the hero's fights at
the fight's length (`MeasuredFights`). A stage keeps its number and name when an earlier one is skipped.

Every hero starts at Low for every number of candidates in 300-second fights, because the first 50 fights cost little
beside Medium precision. Up to 5 candidates start at High where the deviation of an EHRPS fight is 2% of the mean.

- **Fights.** The worn gear has √k times the fights of each of the k candidates in the stage, because every gain is against
  it. That is the least total for the precision (`RankStage.WornFightsPerCandidatesFight`). Each side has its share of the
  margin's square: `1 / (1 + √k)` for the worn gear and the rest for the candidate.
- **Blocks.** A build has a block of fights in a stage, sized for its share from its own deviation in the last stage, or from
  the hero's in the first (`RankStage.Block`). It has top-ups (`RankStage.WithTopUp`) until its margin is within its share,
  with room for the error of the measured deviation. A block has at least 50 fights (`RankPrecisions.LeastFights`). A
  candidate has at most 2,000,000 fights, above the highest measured need: 1,170,000 for one candidate of Sylvie's DPS at
  High precision in 30-second fights.
- **Survivors.** A candidate leaves at a stage's end when it is clearly behind the leader. In Droptimizer it stays until
  Medium precision unless it is clearly behind the worn gear (`RankReach.Base`), since a dungeon's expected gain reads each
  possible gain. At most 500 candidates go on from Low and at most 40 from Medium, or 5 in a round of the customization
  optimizer. The base is in every stage.
- **Clearly behind.** The difference is above `RankRun.ClearErrors` standard errors: 4.3 for 60 candidates and 3 stages, and
  4.7 with 50 degrees of freedom. The error is that of the candidate and the leader together. The bound is a 1% chance for a
  whole ranking that the best candidate leaves by chance, summed over its candidates and stages, so it holds although every
  comparison with one build shares that build's error. In `RankStatisticsTests` the best of equal candidates leaves in at
  most 0.5% of rankings.
- **End.** High precision runs for each candidate that reaches it, one alone included, so the first row has its margin. The
  stages end early when no candidate is left.
- **Equal rows.** A top-up depends on the build's own fights and on the worn gear's mean at its first block of the stage,
  never on their order of arrival. A row is therefore equal in every engine and at any thread count.
- **Ties.** `RankComparison` has the one rule: a row ties another when their difference is within its margin. `RankRow` has the
  margin of the gain and the margin of the difference from the best row. Older saved rankings have the root of the sum of the
  squared margins.

### Hosts

| Engine | Batches run on | Hosts |
| --- | --- | --- |
| `LocalSimEngine` | threads | the desktop app, the local app, the CLI, the engine server |
| `RemoteSimEngine` | the engine server (`POST rankings`, a stream of `RankStreamLine`) | the web app |
| `WorkerSimEngine` | web workers | the browser app |

- `CandidateLimits` has each host's most candidates by role: the candidates of 5 minutes at Low precision, of 50 fights
  each, at 8 threads or workers, for Rime (DPS), Helena (EHRPS) and Sylvie (HPS). The fights are the same for each focus, so
  a role's limit is too. The
  [benchmarks](../benchmarks/README.md#rankings) measure them.
- `MeasuredFights` has each hero's standard deviation by focus and fight length, against one enemy.
- `RankingTotal` has a run's total before the start, for the cards and the CLI. It has the thresholds of the warning and
  of the most combinations a run can have. The note about a sample reads the host's `CandidateLimits`.
- `RankingProgress` has a run's step, the stages of the ranking, the current one with its share done, and its finished and
  total candidates. The values, the sample and the full results are steps of their own. `RankRow.Precision` is the stage a
  row ended in, and `RankStageReport.Precision` a stage's name. Older saved rankings have the stage's number alone.
  Its `Parts` are every step and stage with its state, and `SimJob.Ranking` has the last one reported for the job's page.
- `SavedRanking.Details` has the time taken and the engine version. `RankingView.Details` adds the fight, the counts and the
  best row's margin. A ranking saved without details opens.
- A ranking's fights record DPS and the survival measure alone (`MeasureRecorder`). The 10 best rows and the worn gear have full reports.

### Modifiers

- `GearCapacity` in Core (`Customization/`) has the modifier slots of the worn gear, by slot kind, rarity and item
  level, and the weapon and necklace attunement trees. An empty gear slot counts as a Regal piece at item level 315. A
  build with no gear lines has 6 armor pieces, as with one Legendary worn. `GearFit` checks a set of modifiers against
  it, and `BuildModifiers` has a build's modifiers and `ToFit`. The hero panel's limits read the same types.
- `ModifierValues` measures the build less one of each modifier worn, and the build plus one of each other modifier, in
  one stage at Medium precision, a step before the ranking's stages. The errors are near the difference between two
  modifiers. It runs when a candidate changes the capacity, and in each round of `CustomizationRun`.
- `ModifierValueLibrary` keeps the values of the latest 40 measures in `modifier-values.json` of the visitor's data
  folder. The key is a hash of the build, the action list, the fight's settings with the player's seed, the focus and the
  engine's version (`ModifierValueKey`), so a change of any of them is measured again. Runs with an empty seed share values. The CLI measures each time.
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
- `StatScreen` sims as many candidates as the limit, its sample included. A quarter of them at most is a sample of 100
  fights each, with the lowest and highest of each stat and every combination of weapon, relics and Legendary. Each
  combination of weapon, relics and Legendary has at most 50 of its candidates in it.
- `StatFit` is a quadratic in the stat totals, with a constant and a linear part for each combination of weapon, relics
  and Legendary. Its ridge is the one with the lowest held-out error. Its error is that held-out deviation less the
  sims' noise, and at least the noise in the fit.
- The picks are the candidates within 4 errors of the best fit, best first, up to the rest of the fights. Up to half as
  many picks as the sample has are simmed as checks. When they differ from the fit by more than its error, a second fit
  has them too.
- With a largest loss allowed, `ScreenedBag` has two more fits, of the DPS gain and the survival gain in percent. A candidate predicted over the limit
  by more than that fit's error is picked last. Of the places, the first half is for the best candidates predicted within the limit, and the
  rest are for the best of those and the ones between the limit and the error. The least fit of a pick is 4 errors below the best candidate that is
  not over. The checks compare all three fits.
- `ScreenedBag` enumerates, samples and picks, one call each. In the browser app each call runs on a web worker of its
  own, which ends with the call and frees its memory.
- `StatScreenTests` compares the picks with the full rankings in `Fixtures/check-bags`: they have the best candidate or
  a tie of it at a limit of a tenth of each bag. `CheckBagWriter` writes a fixture:
  `SIMFELL_WRITE_CHECK_BAG=rime-dungeon dotnet test tests/FellowshipSim.Tests -c Release --filter CheckBagWriter`.

### Customization optimizer

- A round ranks the 60 modifier swaps with the highest estimates, the best swap of each kind they lack, the moves of 1
  to 4 gem power bonuses that reach a color's next threshold, and every gem and protective enchant change. A swap's
  estimate is the added modifier's value less the removed one's.
- At most 5 candidates go on from Medium precision, because many changes tie near the end.
- Every round has fights of its own. The whole gain is from a separate sim, without the chance that picked the changes.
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
| `data/` | local, not committed: `fights/`, `scripts/` (replay scripts), `reviews/`, `results/` (finished sims), `modifier-values.json` (measured modifier values), `apls/`, `dungeons/`, `profiles/`, `accuracy/`; for the web app `visitors/` and `keys/` (cookie keys) |
| `profiles/<patch>/` | committed: a profile of every hero for a patch, the character's lines alone |
| `reports/` | git-ignored: the reports of `profiles/` |
