# 0217. The web app's pinned top bar, the bars under it and the phone layout

Status: Accepted

## Context

The web app's top bar is sticky, and pages pin their own bars under it. The desktop app has no top bar and sets no
`--header-height`. On a phone (max-width 600px) the sections move to a bar pinned to the window's bottom.

## Decision

- The `.top` bar in `MainLayout.razor.css` is sticky to the window's top at `z-index: 15`. It holds the results
  sidebar, so it stacks above the pages' pinned bars.
- The `.top` and `body::before` rules in `src/FellowshipSim.Web/wwwroot/features/index.html` are a copy of the app's top
  bar styles, whose source is `MainLayout.razor.css`.
- The bars pinned under the top bar read its height from the CSS variable `--header-height`. `shell/headerHeight.js`
  sets it by observing the header element (`MainLayout.OnAfterRenderAsync`).
- `Sim.razor.css` `.steps` is full width under the top bar and sticky at `var(--header-height, 0px)`. In the desktop app
  the offset falls back to 0px.
- `AplDebuggerPage.razor.css` `.decisions` has `scroll-margin-top: calc(var(--header-height, 0px) + 12px)`, so Run
  fight scrolls the decisions to the top beneath the pinned top bar.
- The `ResultsSidebar` backdrop covers the whole page, review iframes included, so a click anywhere outside the sidebar
  closes it.
- On a phone the top bar is one line with the name and the FellowshipLogs account. It slides away as the page scrolls
  down, because `headerHeight.js` moves its top. The sections and Sim results form a bar pinned to the window's bottom.
  The Sim results button is in `.actions`, and `ResultsSidebar.razor.css` puts it in the bar's last place. The sidebar
  leaves a strip of the page showing, and a tap on the strip closes it.
- On a phone `Sim.razor.css` puts the steps and Run sim on one 48px line, the steps scrolling sideways when they do not
  fit, and moves the summary under the bar as the page's first line. The bar moves up with the top bar.

## Consequences

A change to the top bar in `MainLayout.razor.css` needs the same change in the features page's copy.

## Code

- `src/FellowshipSim.Web/wwwroot/features/index.html`: `.top`, `body::before`

- `src/FellowshipSim.UI/Layout/MainLayout.razor`: `MainLayout.OnAfterRenderAsync`
- `src/FellowshipSim.UI/Layout/MainLayout.razor.css`: `.top`, `@media (max-width: 600px)`
- `src/FellowshipSim.UI/Jobs/ResultsSidebar.razor.css`: `.backdrop`, `@media (max-width: 600px)`
- `src/FellowshipSim.UI/Pages/Sim.razor.css`: `.steps`, `@media (max-width: 600px)`
- `src/FellowshipSim.UI/Debugger/AplDebuggerPage.razor.css`: `.decisions`
