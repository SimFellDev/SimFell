# 0386. simfell sims two or more --profile options in turn into one report, and each patch's folder of profiles/ has a profile of every hero

Status: Accepted

## Context

- SimulationCraft has its profiles in one folder for each tier, `profiles/<tier>/<tier>_<class>.simc`.
- A profile with no dungeon lines fights training dummies. `dungeon=<name>` with no `pull` line is a format error.
- A tank's or a healer's HPS and DTPS come from incoming damage. A sim has incoming damage only with
  `incoming_damage=true`.
- `simfell` with no `iterations` line and no `--iterations` runs 100 fights, and `SimProfile.Parse` of the same text
  reads 1,000.
- A sim report is the UI's page of one sim's result (ADRs 0224 to 0227).
- SimulationCraft has its reports as committed files in one folder, `<tier>_Raid.html` and the like. Its home page,
  https://simulationcraft.org/, has links to its downloads, documentation and issues, a welcome text, and its results
  grouped by patch and then by tier, each report one link with a text describing its sim (`~337 ilevel Patchwerk-style`).
- A repository's GitHub Pages site is under the repository's name, `https://simfelldev.github.io/SimFell/`. The app's
  site, `https://simfelldev.github.io/`, is the `SimFellDev/simfelldev.github.io` repository's.
- The app's features page, `src/FellowshipSim.Web/wwwroot/features/index.html`, is a static page of one file: SimFell's
  header, type, colours and widths in its own `<style>`.
- The 12 profiles of `profiles/winter-reset/` at 4 threads take about 30 s with 1,000 iterations and about 2.5 minutes with 5,000
  on the development machine.

## Decision

- **Surface.** `simfell` takes one `--profile` option or several. `Program.cs` reads every profile, then sims each in
  turn with one `LocalSimEngine.SimulateAsync` call, so each profile sims as `simfell --profile <file>` with the same
  options sims it, and `--iterations`, `--threads`, `--seed` and the other setting options are lines at the end of each
  profile. Every profile is read before the first sim, so a profile with a problem ends the run before any sim.
  `--import-fight`, `--player` and `--print-profile` are options of one profile and a usage error with two or more.
  `--output` writes the result to a file.
- **Formats.** `--format text` is the summary of one profile's `SimResult` and the table of two or more profiles' rows,
  both from `TextSummary.Format`. `--format json` is the `SimResult` record of one profile and the `SimProfileReport`
  record of two or more. `--format html` is `SimProfileReportWriter`'s page, with a row for each profile, so one profile
  has the page with its one row.
- **Progress.** `ProgressLine` has the profile's name and its place in the run before the fights when the run has two or
  more profiles.
- **Row.** `SimProfileReportRow.Of` builds a row from a profile's text, its `SimProfile` and its `SimResult`. A row's
  `Profile` is the text `simfell` simmed: the file's text, the options' lines, and a line for each command-line default
  in use (`CliOptions.Text`), so `SimProfile.Parse` of a row's `Profile` reads the sim `simfell --profile` runs and a sim
  of it has the row's numbers. A row of `--import-fight` has the imported profile's text (`SimProfile.Format`). A row's
  hero, role and profile name come from its `SimProfile`. The rows are the profiles in their order, and two profiles of
  one hero are two rows. A row's label is its hero, with its profile name where two rows have the same hero
  (`SimProfileReport.LabelOf`).
- **Stats.** One sim of a profile gives every stat of its row: DPS (`SimResult.MeanDps`) for every row, HPS (`MeanHps`)
  for tanks and healers, DTPS (`MeanDtps`) for tanks. A tank's DPS, HPS and DTPS are of the same fights.
- **Report.** A `SimProfileReport` has the patch, the time and the rows, one row for each `SimProfile`. It is in the
  engine's root beside `SimProfile` and `SimResult`. Each profile has its own fight and settings, so the page's head has
  a fight, an iteration count, a target error or a seed only where every row has the same one.
  `SimProfileReportHead.Of` reads them from the rows' profile texts, for `SimProfileReportWriter.Render` and for the
  reports' landing page.
- **Profiles.** `profiles/<patch>/<patch>_<hero>.simc` is a profile of a hero for a patch, so a patch's profiles are in
  one folder. `profiles/winter-reset/` has the Winter Reset's (5.2.0). The profile's name is its file's name. Each file is a
  whole sim input, so `simfell --profile` of one file sims the fight its row of the folder's report has: the
  character's lines, the `Default` dungeon's lines, the action list, and `incoming_damage=true` for a tank or a healer.
  That line alone gives the standard party (`StandardParty`) and the default damage pattern (`DamagePatternDefaults`).
  Every file of a folder has the same dungeon lines, so the rows of the folder's report compare.
- **Reports.** `reports/<patch>.html` and `reports/<patch>.json` are the committed report of `profiles/<patch>/`, so a
  report has the numbers of the engine at its commit and a deployment copies files alone. `tools/write-reports.sh <patch>`
  sims every file of the folder with 5,000 iterations and 4 threads, once for each file of the report.
  `ReportsFolderTests` checks a report's rows by profile name against the folder's file names, and its page's rows
  against its record's rows.
- **Publication.** The Reports workflow deploys the repository's GitHub Pages site with GitHub's Pages actions, on a push
  to `main` with a change to `reports/`, to `tools/reports-index.cs` or to the workflow's file. The reports are at
  `https://simfelldev.github.io/SimFell/reports/`. `tools/reports-index.cs` writes the site's folder: a copy of each
  report's page, the landing page `reports/index.html`, and a root `index.html` leading to `reports/`. A report's page
  is one file with its numbers in it. The tool's reports are the `.json` files `git ls-files` names under `reports/`,
  each with its committed `.html` file.
- **Landing page.** The landing page is SimulationCraft's home page in SimFell's style. It has the features page's
  header, type, colours and widths in its own `<style>`, so it is one file as the features page is. Its header links
  the app, the features page, `docs/SIMULATING.md`, the issues and the repository. Its welcome text has the README's
  two sentences on SimFell, the features page's sentence on the sim results, the `profiles/` folder with the newest
  report's folder, and a request to open an issue about a profile or a number that looks wrong. Its results are grouped
  by patch, newest first (`GamePatch.Released`), and each report has its name as a heading and one link to its page.
- **Link.** Every fact of a report's link comes from its record, so a new report needs no change to the tool. The
  tool references FellowshipSim.Engine and reads the record as a `SimProfileReport`. The link's text is the count of the
  rows' heroes and the fight every row has (`SimProfileReportHead.Fight`: the dungeon and its level). The line under it
  has the iterations every row has (`SimProfileReportHead.Iterations`) and the day of `CreatedAt`. The heading is the
  record's file name without its extension, the name of its `profiles/` folder. Every link to a report is relative,
  since the site is under `/SimFell/`.

## Code

- `src/FellowshipSim.Cli/Program.cs`
- `src/FellowshipSim.Cli/CliOptions.cs`: `CliOptions.ProfilePaths`, `CliOptions.Text`, `CliOptions.OutputPath`
- `src/FellowshipSim.Cli/TextSummary.cs`: `TextSummary.Format`
- `src/FellowshipSim.Cli/ProgressLine.cs`: `ProgressLine.Report`
- `src/FellowshipSim.Engine/SimProfileReport.cs`: `SimProfileReport.LabelOf`
- `src/FellowshipSim.Engine/SimProfileReportRow.cs`: `SimProfileReportRow.Of`
- `src/FellowshipSim.Engine/SimProfileReportHead.cs`: `SimProfileReportHead.Of`
- `src/FellowshipSim.Reports/SimProfileReportWriter.cs`: `SimProfileReportWriter.Render`
- `profiles/winter-reset/`: the Winter Reset's profiles
- `tests/FellowshipSim.Tests/ProfilesFolderTests.cs`: `ProfilesFolderTests`
- `reports/`: the Winter Reset's report
- `tools/write-reports.sh`
- `tools/reports-index.cs`
- `.github/workflows/reports.yml`
- `tests/FellowshipSim.Tests/ReportsFolderTests.cs`: `ReportsFolderTests`
