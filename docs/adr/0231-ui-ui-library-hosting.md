# 0231. FellowshipSim.UI hosting, build assets and browser constraints

Status: Accepted

## Context

FellowshipSim.UI runs in the web app, the browser app and the MAUI desktop app. A clean checkout has no CodeMirror
bundle when MSBuild reads the project's items. Ad blockers' social lists hide elements with class names such as
`.share-button`. The part of an address after `#` never reaches a server.

## Decision

- `FellowshipSim.UI.csproj` references the `Microsoft.AspNetCore.Components.Web` and `Microsoft.Extensions.Http`
  packages in place of the ASP.NET Core framework, because the MAUI desktop app hosts the library too.
- The `AddCodeMirrorBundle` target adds `wwwroot/lib/codemirror/codemirror.js` to the static web assets during the
  build, after `BundleCodeMirror`.
- The Share build button in `HeroEditor` has the accent style of Run sim and sits at the toolbar's end. Its CSS class
  `build-link-button` avoids the word share.
- `HeroEditor` renders every hero's portrait as a `GameIcon` inside a hidden div when the page loads, so the hero menu
  opens with its portraits already drawn.
- `SharedBuild` reads the share link in `OnAfterRender` after the first render, because a prerender has no build.
- Only the packaged app registers `AppUpdates`, so `UpdateBanner` shows a banner there alone. The website and the
  desktop app show none.

## Code

- `src/FellowshipSim.UI/FellowshipSim.UI.csproj`: package references, `AddCodeMirrorBundle`
- `src/FellowshipSim.UI/Build/HeroEditor.razor`: `.build-link-button`, the hidden portrait div
- `src/FellowshipSim.UI/Pages/SharedBuild.razor`: `SharedBuild.OnAfterRender`
- `src/FellowshipSim.UI/Layout/UpdateBanner.razor`: `UpdateBanner.OnInitializedAsync`
