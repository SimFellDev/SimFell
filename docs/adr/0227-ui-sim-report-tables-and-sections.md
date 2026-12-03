# 0227. The sim report's sections, tables and saved-result fallbacks

Status: Accepted

## Context

A page can show several sim reports at once, and a report is also saved as a standalone HTML file. Saved sims from
earlier versions lack fields later versions add. The report's damage and aura tables follow FellowshipLogs's
presentation.

## Decision

- A sim is a tank's when `Result.MeanExternalHealingRequired` is not null. A tank hero's heals are its self-sustain.
- A sim saved before the full report existed has `AbilityDps` alone, and `SimJobResult` shows only a DPS per ability
  table for it.
- `SimJobResult.Settings` feeds Replay in debugger. It is null for a sim saved before sims kept their settings, and
  `CanReplay` is then false.
- `SimJobResult` renders its outline after its sections, so the outline has each section the sections named through
  `Section`. In the app a link opens its section and scrolls to it through `report/outline.js`. In a saved HTML report
  the link is the page's anchor.
- `SimJobResult._idPrefix` is random per instance. Section element IDs stay unique when a page shows several reports.
- `OnAfterRenderAsync` and `DisposeAsync` catch `JSDisconnectedException`, because the page, and the report with it, is
  already gone.
- `AbilityCells` shows an ability's damage as FellowshipLogs shows it: share, bar, damage. The bar is the row's share
  of the row with the most damage.
- The aura uptime cell follows FellowshipLogs: the share, then when the aura was up in one typical fight.
- In `HealingGroups` with `self` set, a row with absorbs alone on the hero is a tank's shield on itself, and its
  absorb applications count as its hits.
- In `SimJobResult.razor.css`, `details.section` is a block, so its parts are 12px apart by margin
  (`details.section > * + *` `margin-top`).
- The icon in `.report-table td.name` is inline (`vertical-align: middle`, `margin-right: 8px`), so the name cell stays
  a table cell.
- The buff timeline `.amount .spans` has width 0 with `flex: 1 1 0` and `min-width: 120px`. Its SVG view box is 1000
  wide and would otherwise make the timeline and the table 1000px wide. It takes the width the column leaves.

## Code

- `src/FellowshipSim.UI/Jobs/SimJobResult.razor`: `SimJobResult.Settings`, `SimJobResult.CanReplay`,
  `SimJobResult.Section`, `SimJobResult._idPrefix`, `SimJobResult.OnAfterRenderAsync`, `SimJobResult.DisposeAsync`,
  `SimJobResult.AbilityCells`, `SimJobResult.AuraTable`, `SimJobResult.HealingGroups`
- `src/FellowshipSim.UI/Jobs/SimJobResult.razor.css`: `details.section`, `.report-table td.name`, `.amount .spans`
