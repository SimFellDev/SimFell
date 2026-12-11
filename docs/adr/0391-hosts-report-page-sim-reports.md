# 0391. A report's page has each profile's sim report, a Vue app

Status: Accepted

## Context

- SimulationCraft's report of several profiles is one HTML file. A bar's tooltip has the maximum, the quartiles, the
  mean, the median and the minimum of the profile's fights, and a click on a bar opens the profile's results.
- The app's report, a published page and a saved file show the same sim result.
- The sim results of 12 profiles as JSON are about 7 MB, and 1 MB compressed.

## Decision

- **Project.** FellowshipSim.Reports has `SimProfileReportWriter` and the client, `client/`: Vue and TypeScript, built by
  Vite into one script and one stylesheet for each of the page and the app. The project's build runs the npm build and embeds the page's files.
  FellowshipSim.Engine, a reference of the browser app, therefore needs no Node.js and has no script in it.
- **Page.** A page is one file. C# writes the bar charts and the table, so they need no script. Each profile has its
  `SimReportData` in a `<script type="application/json">` of its own, so the page parses a profile's data when its report
  opens.
- **App.** `SimJobResult` mounts `SimReport.vue` from FellowshipSim.UI's `wwwroot/lib/report` with its result's
  `SimReportData` as JSON, so the app and the pages have one report. Its buttons stay in Blazor.
- **Address.** A profile's report is at `#<profile name>`, so a link names a profile and the browser's Back button leads
  to the charts. The second row of one profile name has `-2` after it.
- **Tooltips.** The page has the app's `tooltip.js` and stylesheets, from FellowshipSim.UI's `wwwroot`. A DPS or HPS
  bar's tooltip has `DpsDistribution`'s quartiles, from every fight of the sim.
- **Numbers.** `ShortNumberConverter` writes seven significant digits, more than any number the report shows.
- **Icons.** `LogIcons` finds an icon by combat log ID or name. `SimReportIcons` has the icons of one result's names and
  IDs.
- **Types.** `client/src/simReport.ts` is `SimReportData`'s records as TypeScript. `SimReportTypesTests` compares the two,
  and writes the file with `SIMFELL_WRITE_REPORT_TYPES=1`.
- **Record.** The `SimProfileReport` JSON has the rows alone, so a committed `reports/<patch>.json` stays small.

## Code

- `src/FellowshipSim.Reports/SimProfileReportWriter.cs`: `SimProfileReportWriter.Render`
- `src/FellowshipSim.Reports/SimReportData.cs`, `SimReportIcons.cs`, `ShortNumberConverter.cs`, `ReportClient.cs`
- `src/FellowshipSim.Reports/client/src/pages.ts`: `startPages`
- `src/FellowshipSim.Reports/client/src/SimReport.vue`
- `src/FellowshipSim.Core/Engine/DpsDistribution.cs`: `DpsDistribution.Of`
- `src/FellowshipSim.Core/Import/LogIcons.cs`
- `tests/FellowshipSim.Tests/SimReportTypesTests.cs`
