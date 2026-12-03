# 0232. The condition builder's scripts leave rendering to Blazor

Status: Accepted

## Context

Blazor renders the value picker's options and listens for events at the document. A click on a dialog's backdrop targets
the dialog element itself, and a click inside targets its content. The value picker lists the condition kinds in a fixed
order.

## Decision

- `valuePicker.js` filters, selects and focuses alone, and Blazor renders every option. The module sets only `hidden`,
  `aria-selected` and `aria-activedescendant` on options and the list's left offset. It adds no node and moves none.
- `valuePicker.js` dispatches a bubbling `mousedown` on the selected option, because Blazor's handlers listen at the
  document.
- `conditionReference.js` closes the dialog when `event.target` is the dialog.
- The `--kind-<id>` colours in `app.css` are one per `ConditionKind` id for the value picker. The picker lists kinds in
  this order, so each kind's hue is far from the hues of the kinds beside it.

## Code

- `src/FellowshipSim.UI/wwwroot/apl/valuePicker.js`
- `src/FellowshipSim.UI/wwwroot/apl/conditionReference.js`
- `src/FellowshipSim.UI/wwwroot/css/app.css`: `--kind-<id>`
