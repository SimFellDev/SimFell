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
- The Release workflow's web app job publishes a static site, and its runner has no `data/` folder.
- The 12 profiles of `profiles/hr/` at 1,000 iterations and 4 threads take about 30 s on the development machine.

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
  `SimProfileReportWriter.Render` reads them from the rows' profile texts.
- **Profiles.** `profiles/<patch>/<patch>_<hero>.simc` is a profile of a hero for a patch, so a patch's profiles are in
  one folder. `profiles/hr/` has the Halloween reset's (0.5.1.0). The profile's name is its file's name. Each file is a
  whole sim input, so `simfell --profile` of one file sims the fight its row of the folder's report has: the
  character's lines, the `Default` dungeon's lines, the action list, and `incoming_damage=true` for a tank or a healer.
  That line alone gives the standard party (`StandardParty`) and the default damage pattern (`DamagePatternDefaults`).
  Every file of a folder has the same dungeon lines, so the rows of the folder's report compare.
- **Publication.** The Release workflow's web app job sims every file of `profiles/hr/` with 5,000 iterations and 4
  threads and writes `reports/hr.html` and `reports/hr.json`. The site is a static site, so a page written at release
  time needs no server.

## Code

- `src/FellowshipSim.Cli/Program.cs`
- `src/FellowshipSim.Cli/CliOptions.cs`: `CliOptions.ProfilePaths`, `CliOptions.Text`, `CliOptions.OutputPath`
- `src/FellowshipSim.Cli/TextSummary.cs`: `TextSummary.Format`
- `src/FellowshipSim.Cli/ProgressLine.cs`: `ProgressLine.Report`
- `src/FellowshipSim.Engine/SimProfileReport.cs`: `SimProfileReport.LabelOf`
- `src/FellowshipSim.Engine/SimProfileReportRow.cs`: `SimProfileReportRow.Of`
- `src/FellowshipSim.Engine/SimProfileReportWriter.cs`: `SimProfileReportWriter.Render`
- `profiles/hr/`: the Halloween reset's profiles
- `tests/FellowshipSim.Tests/ProfilesFolderTests.cs`: `ProfilesFolderTests`
- `.github/workflows/release.yml`: the web app job's Sim the hr profiles step
