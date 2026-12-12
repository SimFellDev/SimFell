# 0397. Conventions 1 to 4: the build checks `var`, and tools/conventions.cs checks the rest

Status: Accepted

## Context

- Conventions 1 to 4 of `CLAUDE.md` are `var` for a local, named constants for literals, names of two or more letters,
  and named records in place of tuples. Convention 5 is typed lookups (ADR 0395).
- A literal, a name or a tuple is a node of a file's syntax tree. Roslyn parses a `.cs` file and the `@code` of a
  `.razor` file with no compilation of its project.
- The analyzer rule IDE0007 has `var` for a local. `EnforceCodeStyleInBuild` runs the IDE rules in `dotnet build`.

## Decision

- **Convention 1, `var`.** `.editorconfig` has `csharp_style_var_for_built_in_types`, `csharp_style_var_when_type_is_apparent`
  and `csharp_style_var_elsewhere` at `true:error`, and `Directory.Build.props` has `EnforceCodeStyleInBuild`. An
  explicit local type is error IDE0007 in every project and single-file script. A numeric literal has the local's type
  (`0.0`, `0f`, `0L`).
- **Conventions 2 to 5, `tools/conventions.cs`.** A single-file Roslyn tool reads every `.cs` file git tracks and the
  `@code` and `@functions` of every `.razor` file, outside `Generated/`, `obj/`, `bin/`, `node_modules/` and `.git/`.
  Markup in an `@code` method is blanks before the parse, so a site's line is its file's line. It counts five rules per
  file:

  | Rule | Site | Exceptions |
  | --- | --- | --- |
  | `tuple` | a tuple type, a tuple expression, an anonymous object creation | a deconstruction's target and value, a `foreach` deconstruction |
  | `name` | a declared identifier of one letter: a local, field, parameter, designation, `foreach`, `catch` or query variable, type, delegate, method, local function, property, event or enum member | a `for` counter and a local a `for` of its block steps, a lambda's or anonymous method's parameter, a type parameter |
  | `number` | a numeric literal other than `0` and `1` (`-1` is the literal `1`) | a `2` as a factor of `*` or `*=` or the divisor of `/` or `/=`, a `0.5` as a factor of `*` or `*=`, a named argument's value, an interpolation's alignment, an attribute's argument, an enum member's value, the initializer of a `const` field or local, a `static readonly` field or a static get-only property, the files under `tests/` |
  | `string-literal` | a string literal (UTF-8 too) as an operand of `==` or `!=`, in a constant pattern or `case` label, as an indexer's argument, as an argument of `Equals`, `StartsWith`, `EndsWith`, `Contains`, `Compare` or `CompareOrdinal`, or as the key argument of `ContainsKey`, `TryGetValue`, `GetValueOrDefault`, `TryAdd`, `GetOrAdd`, `AddOrUpdate`, `Remove`, `TryRemove`, `GetProperty` or `TryGetProperty` | the initializers of the `number` rule, the files under `tests/` |
  | `string-key` | ADR 0395's string-keyed types and calls in FellowshipSim.Core and FellowshipSim.Engine | the files of `tools/conventions-edge.tsv` |

  A lambda or local function in an initializer is code, for `number` and `string-literal`.
- **Tolerances.** A floating-point comparison's tolerance is a member of `Tolerance`: `Comparison`, `Change`,
  `Rounding`, `CountRounding`, `AplTruth` and `AplEquality`. `Rounding` and `CountRounding` are each the slack before
  a quotient rounds to a whole count: `Rounding` (1e-6) in `PeriodicEffect`'s tick count, Reaper's Reprieve's tick
  count and Rend's frame count, and `CountRounding` (1e-9) in the other counts. A constant of another meaning with one
  of these values belongs to its own class: `CooldownState.LeastRechargeRate`,
  `MonteCarloSimulator.LeastTrashDamageShare`, `PeriodicEffect.LeastPartialTickSeconds`, `Polynomial.LeastHalvingWidth`
  and `EnemyTarget.LeastHealthSeconds`. FellowshipSim.Codex.Generators has no reference to Core, and its
  `CreatureAbilityText.ComparisonTolerance` is its own.
- **The log's strings.** The strings the replay compares are enums: `LogAuraType` (`LogAura.Type`, `LogAbsorbAura.Type`,
  `ReplayCommand.AuraEventType`), `LogEventType` (`LogResourceSnapshot.Event`), `CommandKind`, `EnemyRemovalReason` and
  `LogActorType`. The text tables `LogAuraTypes`, `LogEventTypes`, `CommandKindText` and `EnemyRemovalReasonText` have
  the log's string of each member. `ReplayScriptBuilder` writes the kinds and reasons from `CommandKindText` and
  `EnemyRemovalReasonText`, and the aura and event types as the log's own text. Each enum read from JSON has a
  converter of its own (`LogAuraTypeConverter`, `LogEventTypeConverter`, `CommandKindConverter`,
  `EnemyRemovalReasonConverter`):
  - a member's string is the member;
  - any other string and a null are `Other`, and a null or absent `reason` is null;
  - a number, a boolean, an object or an array throws a `JsonException`.

  `ReplayScript.FromJson` reads the `schema` property before the commands, so a script of another schema fails on its
  schema.
- **The baseline.** `tools/convention-baseline.tsv` has a row per file and rule with a count above zero, and `check`
  fails on a file above or below its row. `check --update` lowers rows and adds none; `baseline` writes a first file
  and refuses an existing one.
- **The edge list.** `check` fails on a row of `tools/conventions-edge.tsv` that matches no file of
  FellowshipSim.Core or FellowshipSim.Engine, and on a row that exempts a file with no `string-key` site
  (`Commands.EdgeRows` is `EdgeCheck.Fail`).
- **CI.** The Comments job of `.github/workflows/tests.yml` runs `dotnet run tools/conventions.cs -- check` after the
  comment lint. The build's IDE0007 fails every job with a build.
- `count --sites <rule>` lists each site with its file and line, and `count --root <folder>` counts another tree.

## Code

- `tools/conventions.cs`: `Conventions.Of`, `Conventions.NumberExempt`, `Conventions.Halves`, `Conventions.Initializer`,
  `Conventions.StringCounted`, `Conventions.DeclaredIdentifier`, `Conventions.ForCounter`, `Conventions.Deconstructs`,
  `RazorText`, `FileKinds`
- `tools/convention-baseline.tsv`, `tools/conventions-edge.tsv`
- `.editorconfig`, `Directory.Build.props`
- `.github/workflows/tests.yml`: the step "Check the convention baseline"
- `src/FellowshipSim.Engine/Replay/LogAuraType.cs`, `LogAuraTypeConverter.cs`, `LogEventType.cs`,
  `LogEventTypeConverter.cs`, `CommandKind.cs`, `CommandKindConverter.cs`, `CommandKindText.cs`, `EnemyRemovalReason.cs`,
  `EnemyRemovalReasonConverter.cs`, `EnemyRemovalReasonText.cs`, `ReplayScript.cs` (`ReplayScript.FromJson`),
  `ReplayScriptBuilder.cs`
- `src/FellowshipSim.Core/Engine/Tolerance.cs`
