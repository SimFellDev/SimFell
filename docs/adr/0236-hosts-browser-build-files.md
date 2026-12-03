# 0236. Each browser app build has its own file names and keeps every app type through trimming

Status: Accepted

## Context

GitHub Pages lets a browser keep an older build's start files and scripts for 10 minutes. `Catalog` finds heroes,
talents, traits and gear by reflection. Sims, results and reviews pass between the page and its workers as JSON of the
engine's own records.

## Decision

- `FellowshipSim.Web.csproj` enables `JsonSerializerIsReflectionEnabledByDefault`.
- `OverrideHtmlAssetPlaceholders` gives `index.html`'s `#[.{fingerprint}]` placeholders and import map each build's file
  names, so a browser with an older build's start files never starts that build again.
- The csproj's `BuildStamp` assembly metadata is the UTC build time (`yyyyMMddHHmmss`). `SimWorkerPool.BuildStamp` puts it
  on the sim scripts' addresses, so a browser never runs a script of an older build with this build's app.
- The csproj roots FellowshipSim.Core, FellowshipSim.Engine, FellowshipSim.Logs and FellowshipSim.UI from trimming
  (`TrimmerRootAssembly`), so trimming keeps every type of the app's own assemblies.

## Code

- `src/FellowshipSim.Web/FellowshipSim.Web.csproj`
- `src/FellowshipSim.Web/SimWorkerPool.cs`: `SimWorkerPool.BuildStamp`
