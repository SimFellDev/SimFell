# 0247. The browser app's loading page starts Blazor and explains a failed start

Status: Accepted

## Context

`splash.js` is a plain script with no file of the app's build, so it runs when the build's files do not load. The build
fills in each build's file names in `index.html`: the `#[.{fingerprint}]` placeholders of the style sheet links and the
import map script. A deploy removes the earlier build's files from the site, so a 404 on a file the page names means a
new version. A page script whose load failed has no status of its own. The runtime reports a failed start as an uncaught
error (an `error` event or an `unhandledrejection`), and `Blazor.start` then never ends. The file, the server's answer and
the error's text mean nothing to most visitors.

## Decision

- `splash.js` downloads the runtime's bundle through `bundle.js`, starts Blazor from it and shows the error dialog when
  the app cannot start. With no bundle named (the dev server, a publish before `tools/bundle-browser-app.cs`), it starts
  Blazor with the runtime's own download of each file.
- `explain` gives a `'status'` problem with code 404 the title `SimFell update` and the action `'update'`: one button,
  Install update.
- `scriptProblem` fetches the failed script's address with cache mode `no-store`. The server's answer says whether the
  script is missing (a new version), refused or out of reach.
- `onStartError` shows the dialog for an uncaught error while the loading page shows.
- `resetCache` fetches fresh copies (cache mode `reload`) of the page and of every script and style sheet it names, over
  the browser's kept ones. It adds `bundle.js` to those addresses, since `bundle.js` is `splash.js`'s own import and no
  page names it. It then sets the sessionStorage key `simfell-fresh-start` (`FreshKey`) and reloads the page. The next
  start reads and removes that key and takes the bundle from the server. The browser's storage (builds, results, fights)
  keeps its contents.
- `splash.js` sets `--splash-progress` as the bundle's bytes arrive. With no bundle, `blazor.webassembly.js` sets
  `--blazor-load-percentage` as each file arrives, and the width of `.splash-bar-fill` falls back to it.
- `.splash-error` is a flex box, which the `hidden` attribute alone leaves shown, so the rule `.splash-error[hidden]` sets
  `display: none`.
- The dialog's `details` element is closed until the visitor opens it.

## Code

- `src/FellowshipSim.Web/wwwroot/splash.js`: `explain`, `scriptProblem`, `onStartError`, `resetCache`, `FreshKey`,
  `setProgress`, `start`
- `src/FellowshipSim.Web/wwwroot/splash.css`: `.splash-bar-fill`, `.splash-error[hidden]`, `.splash-error-details`
- `src/FellowshipSim.Web/wwwroot/index.html`
