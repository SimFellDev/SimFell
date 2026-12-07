# 0386. Two or more --profile options are a bulk sim, and each patch's folder of profiles/ has a profile of every hero

Status: Accepted

## Context

- SimulationCraft has its profiles in one folder for each tier, `profiles/<tier>/<tier>_<class>.simc`.
- A profile with no dungeon lines fights training dummies. `dungeon=<name>` with no `pull` line is a format error.
- A tank's or a healer's HPS and DTPS come from incoming damage. A sim has incoming damage only with
  `incoming_damage=true`.
- `simfell` with no `iterations` line and no `--iterations` runs 100 fights, and `SimProfile.Parse` of the same text
  reads 1,000.
- The Release workflow's web app job publishes a static site, and its runner has no `data/` folder.
- The 12 profiles of `profiles/hr/` at 1,000 iterations and 4 threads take about 30 s on the development machine.

## Decision

- **Surface.** Two or more `--profile` options are a bulk sim. A bulk sim is the same sim once for each profile, so each
  profile sims as `simfell --profile <file>` with the same options sims it, and `--iterations`, `--threads`, `--seed` and
  the other setting options are lines at the end of each profile. `--import-fight`, `--player` and `--print-profile` are
  options of one profile and a usage error with two or more. `--format html` is the page of a bulk sim and a usage error
  with one profile. `--output` writes the result of one profile or of a bulk sim to a file.
- **Entry.** A `BulkSimEntry` is one profile's whole text: the file's text, the options' lines, and a line for each
  command-line default in use (`CliOptions.Text`), so `SimProfile.Parse` of the entry reads the sim `simfell --profile`
  runs. `BulkSimRun` reads every entry before the first sim, so a profile with a problem ends the run before any sim.
- **Row.** A row's `Profile` is its entry's text, so a sim of a row's `Profile` has the row's numbers. A row's hero,
  role and profile name come from that text. The rows are the entries in their order, and two profiles of one hero are
  two rows. A row's label is its hero, with its profile name where two rows have the same hero.
- **Stats.** One sim of a profile gives every stat of its row: DPS (`SimResult.MeanDps`) for every row, HPS (`MeanHps`)
  for tanks and healers, DTPS (`MeanDtps`) for tanks. A tank's DPS, HPS and DTPS are of the same fights.
- **Head.** A `BulkSimReport` has the patch, the time and the rows. Each profile has its own fight and settings, so the
  page's head has a fight, an iteration count, a target error or a seed only where every row has the same one.
  `BulkSimReportWriter` reads them from the rows' profile texts.
- **Profiles.** `profiles/<patch>/<patch>_<hero>.simc` is a profile of a hero for a patch, so a patch's profiles are in
  one folder. `profiles/hr/` has the Halloween reset's (0.5.1.0). The profile's name is its file's name. Each file is a
  whole sim input, so `simfell --profile` of one file sims the fight its row of the folder's bulk sim has: the
  character's lines, the `Default` dungeon's lines, the action list, and `incoming_damage=true` for a tank or a healer.
  That line alone gives the standard party (`StandardParty`) and the default damage pattern (`DamagePatternDefaults`).
  Every file of a folder has the same dungeon lines, so the rows of the folder's bulk sim compare.
- **Publication.** The Release workflow's web app job sims every file of `profiles/hr/` with 5,000 iterations and 4
  threads and writes `reports/hr.html` and `reports/hr.json`. The site is a static site, so a page written at release
  time needs no server.

## Code

- `src/FellowshipSim.Cli/CliOptions.cs`: `CliOptions.ProfilePaths`, `CliOptions.Text`, `CliOptions.OutputPath`
- `src/FellowshipSim.Cli/BulkSimCommand.cs`: `BulkSimCommand.RunAsync`
- `src/FellowshipSim.Engine/BulkSim/BulkSimEntry.cs`: `BulkSimEntry.Sim`
- `src/FellowshipSim.Engine/BulkSim/BulkSimRun.cs`: `BulkSimRun.RunAsync`
- `src/FellowshipSim.Engine/BulkSim/BulkSimReport.cs`: `BulkSimReport.LabelOf`
- `src/FellowshipSim.Engine/BulkSim/BulkSimReportWriter.cs`: `BulkSimReportWriter.Write`
- `profiles/hr/`: the Halloween reset's profiles
- `tests/FellowshipSim.Tests/ProfilesFolderTests.cs`: `ProfilesFolderTests`
- `.github/workflows/release.yml`: the web app job's Write the bulk sim of the hr profiles step
