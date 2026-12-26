# Edit .simc files in VS Code

The extension in `src/FellowshipSim.VsCode` colours, checks and completes every line of a `.simc` file with the engine's
own parsers. It runs offline and needs no .NET install.

The hero is the profile's first character line's. A file of action lines alone has the hero of the nearest folder named
after one (`data/apls/Rime`).

## Overrides and copies

The extension colours, checks and completes each of these lines ([Overrides](SIMULATING.md#overrides)):

| Operation | Example |
| --- | --- |
| an override above the hero line | `override.ability.frost_bolt.coefficient=2.2` |
| an override in the profile's section | the same line below `rime="Base"` |
| an override in a copy's section | the same line below `copy="Longer blitz"` |
| a copy of the profile above | `copy="Longer blitz"` |
| a copy of a named profile | `copy="No blitz change",Base` |
| a character line that replaces or adds in a copy | `talents=...`, `talents+=...` |
| an action line that replaces or adds in a copy | `actions=/frost_bolt`, `actions+=/ice_comet` |

The names in a section are those of its own build, and above the hero line those of every profile of the file. Each name
has its game name or its default beside it. A copy's action lines call the lists of its source and its own. A problem is
underlined on its part of the line: the kind, the record, the value, the number, or the copy's name or source.

## Install

Each release has a .vsix for each platform. To package and install one:

```
cd src/FellowshipSim.VsCode
npm ci
npm run package -- win32-x64
code --install-extension simfell-simc-win32-x64.vsix
```

The platforms are `win32-x64`, `win32-arm64`, `linux-x64`, `linux-arm64` and `all`.
`--version <x.y.z>` sets the version. `npm run package` also writes the token colours into `package.json` from
FellowshipSim.UI's CSS.

To run the extension from its folder, build the language server in Debug, run `npm run build`, and start
`code --extensionDevelopmentPath=src/FellowshipSim.VsCode`.
