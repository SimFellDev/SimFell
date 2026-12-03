# 0269. The Release workflow tags one version per commit and builds each package on its own OS

Status: Accepted

## Context

A zip of macOS or Linux files made on Windows loses the files' run permission. An ahead-of-time compiled browser app
runs sims about three times as fast as the interpreted one, and its first download is larger. GitHub Pages runs Jekyll
by default, and Jekyll leaves out the folders `_framework` and `_content`. A static site answers an address it has no
file for with `404.html`.

## Decision

- The Release workflow (`release.yml`) tags the run's commit `v<version>`, so `git log v0.0.12..v0.0.13` lists a
  version's commits. A commit has one version: a run on a tagged commit keeps its version. A run on any other commit
  raises the highest version among this repository's tags and SimFell-Releases' releases: the patch by default, the
  minor or major when picked.
- The desktop release goes to SimFellDev/SimFell-Releases as the latest release. The app shows a banner when a newer
  release is out.
- The web app goes to SimFellDev/simfelldev.github.io. Its Pages settings serve `main` from the root.
- The secret `SIMFELL_RELEASE` is a fine-grained token with Contents read and write on SimFellDev/SimFell-Releases
  alone. `SIMFELL_PAGES` is the same on SimFellDev/simfelldev.github.io alone.
- The desktop package matrix builds each runtime identifier on its own OS, and the Windows launcher on Windows.
- The web app is published with `RunAOTCompilation=true`.
- The Pages site has a `.nojekyll` file. `index.html` is copied to `404.html`, so every address the app routes opens the
  app.
- `tools/package.cs` packages SimFell into `bin/package` as the Release workflow does: a launcher per platform
  (`SimFell.exe`, `SimFell.command`, `simfell.sh`), `LICENSE.txt` and a self-contained `Runtime/`. The launcher starts
  FellowshipSim.Service with `--Local=true` in a console window. The window opens the browser, and closing it stops
  SimFell. The default is `win-x64` with no version. A build with no version shows no out-of-date banner. The Windows
  launcher builds on Windows, and macOS and Linux packages build on macOS or Linux.

## Code

- `.github/workflows/release.yml`
- `tools/package.cs`
