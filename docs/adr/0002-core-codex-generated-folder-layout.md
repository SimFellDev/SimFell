# 0002. Generated/Codex has one short-named folder per Codex generator

Status: Accepted

## Context

With `RegenerateCodex=true` the compiler writes every source generator's files to
`<output>/<generator assembly>/<generator type>/` under `CompilerGeneratedFilesOutputPath`. For a Codex generator that
folder is the full type name, such as `FellowshipSim.Codex.Generators.AbilityGenerator`. The committed folder is
tracked in git, and short tracked paths are the reason for its folder names.

## Decision

- `FellowshipSim.Core.csproj` sets `EmitCompilerGeneratedFiles` and points `CompilerGeneratedFilesOutputPath` to
  `$(BaseIntermediateOutputPath)codex-generated` when `RegenerateCodex` is `true`.
- The target `CopyCodexGenerated` reads `<output>/FellowshipSim.Codex.Generators/**/*.cs` from that path and copies each
  file into `Generated/Codex/<generator>/`. The folder name is the generator type without its namespace and without its
  `Generator` suffix: `FellowshipSim.Codex.Generators.AbilityGenerator` is `Ability/`.

## Code

- `src/FellowshipSim.Core/FellowshipSim.Core.csproj`: `CompilerGeneratedFilesOutputPath`, target `CopyCodexGenerated`
