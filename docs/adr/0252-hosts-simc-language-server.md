# 0252. The .simc language server speaks LSP 3.17 and the extension runs it self-contained

Status: Accepted

## Context

A Language Server Protocol position is a line index and a UTF-16 character offset in that line. UTF-16 code units are
the units of a C# string. A .vsix packed on Windows has no execute permission on the packaged server.

## Decision

- `LineMap` maps string offsets directly to protocol positions.
- The numeric constants of `SimcLanguageServer` (`FullSync`, `ErrorSeverity`, `WarningSeverity`, `InvokedTrigger`,
  `CharacterTrigger`, `MethodNotFound`) are the values of Language Server Protocol 3.17.
- `SimcLanguageServer.SemanticTokenData` has the protocol's relative encoding, five numbers per token: line delta from
  the previous token, start delta on the same line and absolute start otherwise, length, type index, and no modifiers.
- A completion list of `SimcLanguageServer` has `isIncomplete` true, so the client asks again after each typed part. The
  items containing the typed part follow the items starting with it.
- `extension.js` `activate` starts FellowshipSim.LanguageServer for `.simc` files from the self-contained server in
  `server/`, or from the repository's Debug build (`bin/Debug/net10.0`, the dll run through `dotnet`) when the extension
  runs from its folder.
- `extension.js` runs `chmod 0o755` on the packaged server on platforms other than Windows.
- `package.mjs` publishes each target's language server self-contained for its runtime into `server/`, so the extension
  needs no .NET install and no network. Each package has the repository's `LICENSE` as `LICENSE.txt`. The default target
  is `win32-x64`, and the default version is `package.json`'s.

## Code

- `src/FellowshipSim.LanguageServer/LineMap.cs`: `LineMap`
- `src/FellowshipSim.LanguageServer/SimcLanguageServer.cs`: `SimcLanguageServer.SemanticTokenData`, `SimcLanguageServer.Completion`
- `src/FellowshipSim.VsCode/extension.js`: `activate`
- `src/FellowshipSim.VsCode/package.mjs`
