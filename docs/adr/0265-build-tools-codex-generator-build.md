# 0265. The Codex generators run on net10.0 and regenerate in a build of their own

Status: Accepted

## Context

FellowshipSim.Codex.Generators reads the Codex's data export (`codex-export/`, from `tools/download-codex-export.sh`) as
`AdditionalFiles` through FellowshipAnalyzer.Codex.SDK. The SDK is a net10.0 library. The generator runs in the .NET
SDK's compiler, which is .NET. Analyzer rule RS1041 says a compiler extension for .NET Framework hosts targets
netstandard2.0. An incremental generator's cache compares its models by `Equals`. A generator never reads another
generator's output. An up-to-date build compiles nothing, so the generators write no file. A Codex export other than
the one `codex-export.sha256` names gives other generated files.

## Decision

- FellowshipSim.Codex.Generators targets net10.0, and its project has `NoWarn` RS1041.
- The `AddCodexSdkToAnalyzer` target in `FellowshipSim.Codex.Generators.csproj` puts FellowshipAnalyzer.Codex.SDK
  (`Fellowship.SDK.dll`) beside the generator. A project referencing the generator as an Analyzer gets both, and the
  compiler loads the SDK from there.
- `EquatableArray<T>` is an immutable array compared by its items, so the cache compares a model by value.
  `CatalogGenerator.Entry` is a class with value equality for the same cache.
- `CatalogGenerator` and FellowshipSim.Codex.Generators are separate generators. `Catalog` reads `TalentId`, the
  augmentation `<Type>Id`, `GlyphId`, `GlyphName`, a legendary's `HeroName` and `ItemIds`, the weapon ability IDs, and
  `RelicPassiveId` and `RelicPassiveItems` from an instance.
- `GameTables` writes parts of a partial static class in `FellowshipSim.Core.Import`. Several generators write parts of
  one class (`GameIcons`, `GameHeroData`).
- `DungeonGenerator` reads only dungeon and creature lines in full and skips lines that fail to deserialize.
  `CreatureGenerator` reports a line that does not read.
- `tools/regenerate-codex.sh` builds with `--no-incremental`.
- `tools/check-codex-generated.sh` compares the export's hash with `codex-export.sha256`. With another export, the
  check gives a warning and passes.

## Code

- `src/FellowshipSim.Codex.Generators/FellowshipSim.Codex.Generators.csproj`: `AddCodexSdkToAnalyzer`
- `src/FellowshipSim.Codex.Generators/EquatableArray.cs`: `EquatableArray<T>`
- `src/FellowshipSim.Codex.Generators/GameTables.cs`: `GameTables`
- `src/FellowshipSim.Codex.Generators/DungeonGenerator.cs`
- `src/FellowshipSim.Core.Generators/CatalogGenerator.cs`: `CatalogGenerator`, `CatalogGenerator.Entry`
- `tools/regenerate-codex.sh`
- `tools/check-codex-generated.sh`
