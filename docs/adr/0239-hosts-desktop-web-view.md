# 0239. The desktop app's web view has Blazor's styles, a fixed window and per-platform review links

Status: Accepted

## Context

Blazor handles the desktop app's CSS. `DesktopShell` fills the window, and each tab's panel scrolls inside it. On
Windows the web view's URL loading event has the top frame alone, and the system browser has no route to the virtual
host. On Mac Catalyst the event also has each iframe, and the web view alone has the URL scheme.

## Decision

- `FellowshipSim.Desktop.csproj` sets `EnableDefaultCssItems=false`.
- `wwwroot/index.html` sets `html` and `body` to `overflow: hidden`.
- `MainPage.OnUrlLoading` on Windows: a review iframe loads without the event, and a link opens the file itself in the
  system browser.
- `MainPage.OnUrlLoading` on Mac Catalyst keeps every review address in the web view.

## Code

- `src/FellowshipSim.Desktop/FellowshipSim.Desktop.csproj`
- `src/FellowshipSim.Desktop/wwwroot/index.html`
- `src/FellowshipSim.Desktop/MainPage.cs`: `MainPage.OnUrlLoading`
