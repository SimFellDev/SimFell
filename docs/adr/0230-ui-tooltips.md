# 0230. Every tooltip shows in one bubble that tooltip.js fills and places

Status: Accepted

## Context

A scrolling list or table clips an element inside it. A render can remove a tooltip's anchor element or change its text.
An element with `display: contents` has no box of its own. Tooltips show over cards.

## Decision

- `TooltipLayer` is the one bubble every tooltip shows in, `data-tooltip` text or `Tooltip` content. Blazor renders it
  once, empty, and `tooltip.js` fills, places and hides it. Each frame (`MainLayout`, `DesktopShell`) has one.
- `Tooltip` wraps markup tooltips. An element with a plain text tooltip has `data-tooltip="..."` and no wrapper. The
  `Tooltip` content renders hidden beside the child, and `tooltip.js` copies it into the bubble.
- `tooltip.js` shows the bubble beside the element under the pointer, tapped, or with keyboard focus. The bubble is fixed
  to the window, so no scrolling list or table clips it. It goes on the side `data-tooltip-direction` names (down without
  one) unless the window has no room there.
- Above or below an element wider than the bubble, `tooltip.js` places the bubble at the pointer's x position, as the
  browser's native tooltip is; otherwise it centres the bubble on the element.
- `tooltip.js` `onPointerDown` hides the tooltip on a click, as the browser's native tooltip does. A touch tap shows the
  tapped element's tooltip, and a tap elsewhere hides it.
- `tooltip.js` polls every 250 ms while a tooltip shows, because a render can remove the anchor element or change its
  text.
- A `Tooltip` component's anchor (`.tooltip-anchor`) has `display: contents`, so `tooltip.js` `rectOf` takes the
  rectangle of its content through a `Range`.
- The `--popover` tooltip colour in `app.css` (`#1f1f24`) is a step lighter than the card colour, so a tooltip over a card
  stands out.

## Code

- `src/FellowshipSim.UI/Shared/TooltipLayer.razor`: `TooltipLayer`
- `src/FellowshipSim.UI/Shared/Tooltip.razor`: `Tooltip`
- `src/FellowshipSim.UI/wwwroot/tooltip/tooltip.js`: `rectOf`, `onPointerDown`
- `src/FellowshipSim.UI/wwwroot/css/app.css`: `--popover`
