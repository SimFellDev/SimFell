# 0227. The sim report's sections, tables and saved-result fallbacks

Status: Accepted

## Context

A page can show several sim reports at once, and a report is also saved as a standalone HTML file. Saved sims from
earlier versions lack fields later versions add. The report's damage and aura tables follow FellowshipLogs's
presentation.

## Decision

- A sim is a tank's when `Result.MeanExternalHealingRequired` is not null. A tank hero's heals are its self-sustain.
- A sim saved before the full report existed has `AbilityDps` alone, and `SimReport.vue` shows only a DPS per ability
  table for it.
- `SimJobResult.Settings` feeds Replay in debugger. It is null for a sim saved before sims kept their settings, and
  `CanReplay` is then false.
- `SimReport.vue` renders its outline after its sections, so the outline has each section `ReportSection.vue` named.
- `mount` gives each report an ID prefix of its own. Section element IDs stay unique when a page shows several reports.
- `OnAfterRenderAsync` and `DisposeAsync` catch `JSDisconnectedException`, because the page, and the report with it, is
  already gone.
- `AbilityCells.vue` shows an ability's damage as FellowshipLogs shows it: share, bar, damage. The bar is the row's share
  of the row with the most damage.
- The aura uptime cell follows FellowshipLogs: the share, then when the aura was up in one typical fight.
- In `healingGroups` with `self` set, a row with absorbs alone on the hero is a tank's shield on itself, and its
  absorb applications count as its hits.
- In `report.css`, `details.section` is a block, so its parts are 12px apart by margin
  (`details.section > * + *` `margin-top`).
- The icon in `.report-table td.name` is inline (`vertical-align: middle`, `margin-right: 8px`), so the name cell stays
  a table cell.
- The buff timeline `.amount .spans` has width 0 with `flex: 1 1 0` and `min-width: 120px`. Its SVG view box is 1000
  wide and would otherwise make the timeline and the table 1000px wide. It takes the width the column leaves.

## Code

- `src/FellowshipSim.UI/Jobs/SimJobResult.razor`: `SimJobResult.Settings`, `SimJobResult.CanReplay`, `SimJobResult.OnAfterRenderAsync`,
  `SimJobResult.DisposeAsync`
- `src/FellowshipSim.Reports/client/src/app.ts`: `mount`
- `src/FellowshipSim.Reports/client/src/abilities.ts`: `healingGroups`
- `src/FellowshipSim.Reports/client/src/SimReport.vue`, `ReportSection.vue`, `AbilityCells.vue`, `AuraTable.vue`
- `src/FellowshipSim.Reports/client/src/report.css`: `details.section`, `.report-table td.name`, `.amount .spans`
