# 0397. The code conventions: the build checks `var` in a `.cs` file, and tools/conventions.cs checks six rules

Status: Accepted

## Context

- The five code conventions of `CLAUDE.md` are `var` for a local, named constants for literals, names of two or more
  letters, named records in place of tuples, and typed lookups (ADR 0395).
- A literal, a name, a tuple and a local's declaration are nodes of a file's syntax tree. Roslyn parses C# with no
  compilation of its project.
- The analyzer rule IDE0007 has `var` for a local, and `EnforceCodeStyleInBuild` runs it in `dotnet build`. It reads the
  files of `.editorconfig`'s `[*.cs]` section. A `.razor` file's C# is generated code.
- `Microsoft.AspNetCore.Razor.Language` on nuget.org stops at 6.0.36, and its parse reads a directive attribute's value
  and a component parameter's value as markup text without a compilation of each project.

## Decision

- **The build.** `.editorconfig` has `csharp_style_var_for_built_in_types`, `csharp_style_var_when_type_is_apparent`
  and `csharp_style_var_elsewhere` at `true:error` for `[*.cs]`, and `Directory.Build.props` has
  `EnforceCodeStyleInBuild`. An explicit local type in a `.cs` file is error IDE0007 in every project and in every
  single-file script under the repository root.
- **The tool.** `tools/conventions.cs` is a single-file Roslyn tool (`#:sdk Microsoft.NET.Sdk.Web`). It reads every
  `.cs` and `.razor` file `git ls-files` lists, outside `Generated/`, `obj/`, `bin/`, `node_modules/` and `.git/`;
  `count --root <folder>` reads another tree's files from its folders. A file with `#if` or `#elif` is parsed with no
  symbol, with each symbol of its conditions, and with all of them, and a site counts once.
- **Razor.** `RazorReader` splits a `.razor` file into code units, each parsed in a wrapper on its own first line, so a
  site's line is its file's line:
  - `@code` and `@functions` are class members. In markup, `@(...)` and an implicit expression (`@a.b(c)[d]?.e`,
    `@await ...`) are expressions, `@{ }` is a block, and `@if`, `@for`, `@foreach`, `@while`, `@switch`, `@lock`,
    `@do`, `@try` and `@using (...)` are statements with their `else`, `catch`, `finally` or `while`. The other
    directives are skipped to their line's end. `@@`, `@*...*@`, `<!--...-->` and an `@` after a letter or digit are
    text.
  - The value of an attribute named with `@` is C#, apart from `@formname` and a `:format` or `:event` suffix. On a
    component tag, a parameter of a type other than `string` has a C# value, and a type parameter's value is a type.
    The parameter types are the `[Parameter]` properties of the repository's `.razor` files and `.cs` classes and of
    every `IComponent` type of the shared framework's `Microsoft.AspNetCore.Components*.dll` assemblies.
  - Markup at a statement's start (`<tag ...>` to its close, `@:` to its line's end, an `@` transition) and a template
    (`@<tag>...`, read as `null`) are blanks in the C#, and their own C# is a code unit of its own.
- **The rules.** The tool counts six rules per file. A `.razor` file has every rule.

  | Rule | Site | Exceptions |
  | --- | --- | --- |
  | `var` | a local declaration or `for` header with two or more declarators, in any file; in a `.cs` file, a local declaration or `for` header with an `int`, `uint`, `long`, `ulong`, `float`, `double` or `decimal` type and a numeric literal of another type among its initializer's operands (through parentheses, a sign, a conditional's branches and `+`, `-`, `*`, `/` and `%`: `double duration = 12 + 3 * points`); in a `.razor` file, a `foreach` with a type other than `var`, and a local declaration or `for` header with a type other than `var`, one declarator and an initializer | a `const` local; in a `.razor` file, an initializer of `null`, `default`, target-typed `new()`, a collection expression, an array initializer, a lambda, an anonymous method or `stackalloc`, and a conditional or switch expression with such a branch |
  | `tuple` | a tuple type, a tuple expression, an anonymous object creation, `ValueTuple<...>`, `Tuple<...>`, `ValueTuple.Create`, `Tuple.Create` and `KeyValuePair.Create` (`System.Tuple.Create` too), an `ItemN` member (`?.ItemN` too) | a deconstruction's target and value, a `foreach` deconstruction |
  | `name` | a declared name of a local, field, parameter, designation, `foreach`, `catch` or query variable, type, delegate, method, local function, property, event, enum member or `using` alias, of one letter (`x`, `_x`), one letter and digits (`x1`, `H10`), or two letters whose lower case is no row of `tools/conventions-words.tsv`; a name that starts with one or two lower-case letters before an upper-case letter, those letters no row of the list (`cvGap`); the name of a local, designation, `foreach`, `catch` or query variable or local function ending in a digit (`raw2`) | a `for` counter (a variable of a `for` header, or a local of the same block, that a `for`'s incrementors name), a lambda's or anonymous method's parameter, a type parameter |
  | `number` | a numeric literal other than `0` and `1` (`-1` is the literal `1`) | a `2` or `0.5` as either factor of `*` or the right side of `*=`, and a `2` as the divisor of `/` or the right side of `/=`, under a minus sign too; a named argument's value in an argument list (an invocation's, an object creation's, a constructor initializer's, a base type's); an interpolation's alignment; an attribute's argument; an enum member's value; the initializer of a `const` field or local, a `static readonly` field or a static get-only property; a component parameter's value of one numeric literal in a `.razor` file; the files under `tests/` |
  | `string-literal` | a string literal (UTF-8 too) as an operand of `==` or `!=`; in a constant pattern or `case` label; as an indexer's argument; as any argument or the receiver of `Equals`, `StartsWith`, `EndsWith`, `Contains`, `Compare` or `CompareOrdinal`; as the first argument of `ContainsKey`, `TryGetValue`, `GetValueOrDefault`, `TryAdd`, `GetOrAdd`, `AddOrUpdate`, `Remove`, `TryRemove`, `GetProperty`, `TryGetProperty`, an `Add` of two or more arguments, `WriteString`, `WriteNumber`, `WriteBoolean`, `WriteNull`, `WriteStartObject`, `WriteStartArray`, `WritePropertyName`, `WriteBase64String`, `ValueTextEquals`, `NameEquals`, a method named `Map...`, `NavigateTo`, `Environment.GetEnvironmentVariable` and `Environment.SetEnvironmentVariable`; as any argument of a method of `Path`, `File` or `Directory` and of `new FileInfo(...)` and `new DirectoryInfo(...)`; as the key of a collection initializer's `{ key, value }`; and a word literal three or more times in its file | the initializers of the `number` rule, the files under `tests/`; for the repeated word, a format string of one letter and up to two digits, a literal in an attribute, in markup's C# or in a form of this rule |
  | `string-key` | ADR 0395's string-keyed types, `Func<string, ...>`, `StringComparer` names, keying calls and `string[]` membership lists (read by name or as a member, `this.names`), in FellowshipSim.Core and FellowshipSim.Engine | the files of `tools/conventions-edge.tsv`; a `.Key` of a source with another key type; a local `List<string>` of joined text |

  A lambda or local function in an initializer is code, for `number` and `string-literal`.
- **The word list.** A row of `tools/conventions-words.tsv` is a two-letter name in lower case, a tab and the reason the
  name is a word or a term of the game data, the logs or .NET (`at`, `by`, `ct`, `go`, `hp`, `id`, `in`, `is`, `js`,
  `no`, `of`, `ok`, `on`, `or`, `to`, `up`). The `name` rule reads names of one and two letters, a first segment of one
  or two letters and a local's final digit, so a three-letter name passes it (`ctx`, the codebase's name of a
  `SimulationContext`). The `string-literal` rule's repeat count is three, so a word literal two times in a file passes
  it.
- **The baseline.** `check` fails on a file with more sites of a rule than `tools/convention-baseline.tsv` lists for
  it (0 for a file with no row), and on a row above its file's count. The baseline has no row: every rule has 0 sites
  in every project and every `.razor` file, so a site in any file fails `check`. `check` also fails on a parse error in any code unit and with no baseline
  file. `check --update` lowers rows and adds none; `baseline` writes a first file of every site, and refuses an
  existing file or a tree with a parse error. An exception is a rule of the tool and a sentence of `CLAUDE.md`'s
  Conventions.
- **The edge list.** A row of `tools/conventions-edge.tsv` is the path of one file, a tab and a reason. `check` fails on
  a row whose path is no file of FellowshipSim.Core or FellowshipSim.Engine, and on a row that exempts a file with no
  `string-key` site (`Commands.EdgeRows` is `EdgeCheck.Fail`). `Domain/UnmodeledFeatureList.cs`
  (`UnmodeledFeatureList : List<string>`, `Hero.UnmodeledFeatures`) is display text: the names of a hero's
  customizations the engine has no model of, listed in a replay's review (`ReplayResult.UnmodeledCustomizations`). It has a row of its own, and a type of its
  own so `Hero` holds no `List<string>`.
- **What the syntax shows.** The tool reads syntax with no compilation, and these facts are outside a syntax tree:
  - the parameters of a component of another library, or declared on a base class outside the repository and the
    ASP.NET Core assemblies: their attribute values are text. A `Context="..."` name, an `@inject` name, an `@page`
    route, an `@attribute` argument and the text inside `<!-- -->` are skipped;
  - an `#if` condition with two symbols on and a third off;
  - a `string` parameter with an identity on a per-event path, a comparison of two strings with no literal
    (`enemy.Name == other.Name`: the syntax has no operand types), a string list behind a wrapper type or a `using`
    alias, a string-keyed collection created by target-typed `new()` or `[]`, and a key selector of a method group or a
    block lambda;
  - in a `.razor` file, an explicit type with an initializer of another type (`long total = count;`): the rule counts it,
    and `var` would change the type;
  - a `2` or `0.5` beside `*` or `/` as a value, not a halving or doubling: the rule exempts every such `2` and `0.5`;
  - a JSON property value, JSON written through a helper method of the code's own, a file name inside an interpolated or
    concatenated string, and a repeated literal of other characters (punctuation, markup, format strings);
  - an untracked file.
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
- **JSON and file names.** The replay script's property names are `ReplayScriptFields` constants, the findings JSON's
  `ReplayFindingsFields`, a raw fight file's `RawFightFile` and `FellowshipLogsFields`, and the data folder's file and
  folder names `DataFolderNames` (FellowshipSim.Logs). A renamed member of a serialized type keeps its JSON name with
  `[JsonPropertyName]` (`DpsMoments.SquaredDeviations` and `MonteCarloChunk.SquaredDeviations` are `m2`,
  `AplDocumentVariable.Operation` is `op`).
- **CI.** The Comments job of `.github/workflows/tests.yml` runs `dotnet run tools/conventions.cs -- check` after the
  comment lint. The build's IDE0007 fails every job with a build.
- `count --sites <rule>` lists each site as `path(line): rule, form: line text`, and `count --root <folder>` counts
  another tree.

## Code

- `tools/conventions.cs`: `Conventions.Collect`, `Conventions.VarSite`, `Conventions.OtherTypeLiteral`,
  `Conventions.TupleSite`, `Conventions.RightName`, `Conventions.NameForm`, `Conventions.Local`,
  `Conventions.DeclaredIdentifier`, `Conventions.ForCounter`, `Conventions.NumberExempt`, `Conventions.Halves`,
  `Conventions.Initializer`, `Conventions.LiteralForm`, `Conventions.KeySite`, `Conventions.MembershipTest`,
  `RazorReader`, `ComponentParameters`, `FileKinds`, `Words`, `EdgeFiles`, `Scanner`, `Commands`
- `tools/convention-baseline.tsv`, `tools/conventions-edge.tsv`, `tools/conventions-words.tsv`
- `.editorconfig`, `Directory.Build.props`
- `.github/workflows/tests.yml`: the step "Check the convention baseline"
- `src/FellowshipSim.Engine/Replay/LogAuraType.cs`, `LogAuraTypeConverter.cs`, `LogEventType.cs`,
  `LogEventTypeConverter.cs`, `CommandKind.cs`, `CommandKindConverter.cs`, `CommandKindText.cs`, `EnemyRemovalReason.cs`,
  `EnemyRemovalReasonConverter.cs`, `EnemyRemovalReasonText.cs`, `ReplayScript.cs` (`ReplayScript.FromJson`),
  `ReplayScriptBuilder.cs`, `ReplayScriptFields.cs`, `ReplayFindingsFields.cs`, `RawEventNames.cs`
- `src/FellowshipSim.Logs/RawFightFile.cs`, `DataFolderNames.cs`
- `src/FellowshipSim.Core/Engine/Tolerance.cs`
