# 0259. The browser app's runtime files are one reproducible bundle

Status: Accepted

## Context

A published browser app has one file per assembly, the native runtime and the ICU data, each a request of its own. The
runtime imports its scripts by address. The publish writes `.br` and `.gz` copies of each file, and GitHub Pages
serves neither. Those copies of `index.html` are from before the bundle's address is in it.

## Decision

- The Release workflow runs `tools/bundle-browser-app.cs` on the publish. The browser makes one request for the
  runtime's files, and the loading page checks one hash.
- `tools/bundle-browser-app.cs` puts the runtime files under `_framework` (assemblies, native runtime, ICU data) into one
  gzipped ustar, `simfell.<SHA-256>.tar.gz`. It deletes the bundled files and their compressed copies from the folder
  and writes the bundle's address into `index.html`'s `simfell-bundle` meta. `wwwroot/splash.js`, `sim/worker.js` and
  `wwwroot/bundle.js` load the runtime from the bundle.
- `.js` files stay out of the bundle as separate files. `.br` and `.gz` files stay out of the bundle.
- The bundle is reproducible: entry names are sorted and every entry has one fixed time, so the same files give the same
  bundle and hash.
- The tool deletes `index.html.br` and `index.html.gz`.

## Code

- `tools/bundle-browser-app.cs`
- `.github/workflows/release.yml`
