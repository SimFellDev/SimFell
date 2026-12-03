# 0275. The browser static constructor check runs on a Debug runtime in headless Chrome

Status: Accepted

## Context

- A Debug runtime has debugging on in a browser only. Its interpreter refuses a method with 64 KB of locals ("locals size
  too big"). A generated initializer of that size stops the dev server's app.
- The runtime with `debugLevel` 0 runs such a method.
- The build's fingerprint is in the name of `dotnet.js`. The app's page finds the file through its import map.
- A CI runner's Chrome has no sandbox to start in.

## Decision

- `tests/wasm/static-constructors.mjs` starts the runtime in headless Chrome, runs `WorkerMeasures.StaticConstructors`
  over every static constructor of the browser app's assemblies, and fails when one throws.
- The script finds `dotnet.js` in `wwwroot/_framework` by the pattern `dotnet(.<fingerprint>)?.js`.
- Chrome starts with `--no-sandbox`.
- The script fails when `debugLevel` is 0, because the check would then pass on a failing build.
- `CHROME_PATH` names the browser. Without it, the script takes the first of Chrome's and Edge's usual install paths.

## Code

- `tests/wasm/static-constructors.mjs`
- `src/FellowshipSim.Web/WorkerMeasures.cs`: `WorkerMeasures.StaticConstructors`
