# Edit .simc files in VS Code

The extension in `src/FellowshipSim.VsCode` colours, checks and completes every line of a `.simc` file with the engine's
own parsers. It runs offline and needs no .NET install.

The hero is the profile's first character line's. A file of action lines alone has the hero of the nearest folder named
after one (`data/apls/Rime`).

Each release has a .vsix for each platform. To package and install one:

```
cd src/FellowshipSim.VsCode
npm ci
npm run package -- win32-x64
code --install-extension simfell-simc-win32-x64.vsix
```

The platforms are `win32-x64`, `win32-arm64`, `linux-x64`, `linux-arm64`, `darwin-x64`, `darwin-arm64` and `all`.
`--version <x.y.z>` sets the version. `npm run package` also writes the token colours into `package.json` from
FellowshipSim.UI's CSS.

To run the extension from its folder, build the language server in Debug, run `npm run build`, and start
`code --extensionDevelopmentPath=src/FellowshipSim.VsCode`.
