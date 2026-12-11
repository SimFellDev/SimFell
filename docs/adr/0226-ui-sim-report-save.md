# 0226. A sim report saves as one HTML file and links its sections without a router

Status: Accepted

## Context

The desktop app has no router. A saved report has the app report's tooltips, groups and cast sequence.

## Decision

- `ReportOutline.vue` opens the linked section and scrolls to it on a click, in place of the page anchor.
- Save as HTML writes `SimReportWriter.Render`'s page: one file with the report's `SimReportData`, the script and the
  stylesheet of a report's page (ADR 0391).

## Code

- `src/FellowshipSim.Reports/client/src/ReportOutline.vue`
- `src/FellowshipSim.Reports/SimReportWriter.cs`: `SimReportWriter.Render`
- `src/FellowshipSim.UI/Jobs/SimJobResult.razor`: `SimJobResult.SaveAsync`
