# 0200. Page-wide layout rules in app.css, design-system.css and headerHeight.js

Status: Accepted

## Context

Bars that run the window's full width reach past the page's own width. Scoped CSS keeps class names. An image cannot read
a custom property. Each page load focuses its first heading (`FocusOnNavigate`) for screen readers. A `transform` on an
element holds its fixed descendants inside it. The menu names each page.

## Decision

- `app.css` sets `overflow-x: clip` on the root, because bars that run the window full width reach past the page's own
  width.
- The select chevron in `app.css` is an SVG data URI placed 10px from the edge and 8px from the text. Its stroke colour
  `%23a1a1aa` is the value of `--muted`.
- `app.css` removes the focus outline on `h1` and `h2`, since the focused first heading needs no ring.
- `app.css` widens `main.main` and `div.content` to `min(1760px, 100%)` when they contain `.apl-editor` or
  `.apl-debugger`. The rule reaches `MainLayout`'s `main` and `DesktopShell`'s content. Each selector has an element name,
  so its specificity is higher than the scoped `max-width` rule.
- The `.file-button` class in `design-system.css` is a label around an `InputFile`. The `InputFile` is hidden and keeps
  keyboard focus, so the label reads as a button.
- On a phone (`max-width: 600px`), `design-system.css` makes a dialog a sheet up from the window's bottom at full width.
  Its head is pinned while its body scrolls, and its buttons are 44px. The `.modal` has `overflow: clip`, so the head can
  stick.
- `headerHeight.js` keeps `--header-height` at the pinned web app top bar's height for the bars pinned under it. The
  height changes as the bar wraps. On a phone the bar slides away on scroll down and returns on scroll up, and the bars
  under it move with it. The bar moves by its own `top`, because a `transform` would hold the fixed bottom bar and
  sidebar inside it.
- `Card.Title` is null when the section is the whole page, because the menu already names the page.

## Code

- `src/FellowshipSim.UI/wwwroot/css/app.css`
- `src/FellowshipSim.UI/wwwroot/css/design-system.css`: `.file-button`, `.modal`
- `src/FellowshipSim.UI/wwwroot/shell/headerHeight.js`
- `src/FellowshipSim.UI/Shared/Card.razor`: `Card.Title`
