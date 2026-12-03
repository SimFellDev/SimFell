# 0226. A sim report saves as one HTML file and links its sections without a router

Status: Accepted

## Context

The desktop app has no router. A stylesheet of another origin (the fonts) has unreadable rules. A checkbox's state is a
property, and a copy of markup keeps attributes alone.

## Decision

- `outline.js` opens the linked section and scrolls to it on a click in a sim report's outline (`SimJobResult`), in place
  of the page anchor. A saved report has the anchor alone.
- `saveReport.js` saves a sim report shown in the app as its own HTML file: the report markup with the app's
  stylesheets, minus elements marked `data-save-skip` (the save button). It inlines the rules of a sheet and of the
  sheets it imports (scoped component styles). A sheet of another origin becomes a link.
- `saveReport.js` copies each checkbox's state with `toggleAttribute`.

## Code

- `src/FellowshipSim.UI/wwwroot/report/outline.js`
- `src/FellowshipSim.UI/wwwroot/report/saveReport.js`
