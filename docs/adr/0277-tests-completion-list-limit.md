# 0277. Language server completion tests type a prefix past the list's limit

Status: Accepted

## Context

A completion list has at most `CodeEdits.MaxItems` (50) items. The keys `dungeon` and `pull` are past the first 50.

## Decision

`SimcLanguageServerTests` types a prefix (`dun`, `pu`) to bring `dungeon` and `pull` into the completion list.

## Code

- `src/FellowshipSim.Core/APL/Editing/CodeEdits.cs`: `CodeEdits.MaxItems`
- `tests/FellowshipSim.Tests/Simc/SimcLanguageServerTests.cs`: `SimcLanguageServerTests`
