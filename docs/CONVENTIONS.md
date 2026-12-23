# Code conventions

This page has the exact rules of the build's `var` check and of `tools/conventions.cs`, with every exception. The other
conventions of a change are in [Contributing](../CONTRIBUTING.md#follow-the-conventions).

## Local variables (`var`)

A local uses `var` wherever its initializer has the declared type, and a numeric literal has that type (`0.0`,
`0f`, `0L`). A local declaration or a `for` header has one declarator; a `const` local is outside the rule. In a
`.cs` file the build enforces `var`: `.editorconfig` has the three `csharp_style_var_*` rules at `error` for
`[*.cs]`, and `Directory.Build.props` has `EnforceCodeStyleInBuild`. An explicit local type is error IDE0007 in every
project and in every single-file script under the repository root. `tools/conventions.cs`'s `var` rule has the other
forms: a local declaration or `for` header with two or more declarators, in any file; in a `.cs` file, a local
declaration or `for` header with an `int`, `uint`, `long`, `ulong`, `float`, `double` or `decimal` type and a numeric
literal of another type among its initializer's operands (through parentheses, a sign, a conditional's branches and
`+`, `-`, `*`, `/` and `%`: `double duration = 12 + 3 * points`); and in a `.razor` file, a `foreach` with a type
other than `var`, and a local declaration or `for` header with a type other than `var`, one declarator and an
initializer. The `.razor` form has an exception: an initializer of `null`, `default`, target-typed `new()`, a
collection expression, an array initializer, a lambda, an anonymous method or `stackalloc`, and a conditional or
switch expression with such a branch.

## Literals (`number`, `string-literal`)

A numeric literal other than `0` and `1` is a named constant (`-1` is the literal `1`). The exceptions are a `2` or
`0.5` that halves or doubles (either factor of `*`, the right side of `*=`, and a `2` as the divisor of `/` or the
right side of `/=`, under a minus sign too), a named argument's value in an argument list (`count: 2`: an
invocation's, an object creation's, a constructor initializer's, a base type's), an interpolation's alignment
(`{value,8}`), an attribute's argument, an enum member's value, the initializer of a `const` field or local, of a
`static readonly` field and of a static get-only property, a component parameter's value of one numeric literal in a
`.razor` file (`<GameIcon Size="36" />`), and test data (the files under `tests/`). The value of a parameter of a
component of another library, or declared on a base class outside the repository and the ASP.NET Core assemblies, is
markup text. A lambda or local function in such an initializer is code. A string literal (UTF-8 `"..."u8`
too) outside those initializers and test data is a named constant where code:
- compares it: an operand of `==` or `!=`, a constant pattern or `case` label, and any argument or the receiver of
  `Equals`, `StartsWith`, `EndsWith`, `Contains`, `Compare` and `CompareOrdinal`;
- keys a lookup with it: an indexer's argument, the first argument of `ContainsKey`, `TryGetValue`,
  `GetValueOrDefault`, `TryAdd`, `GetOrAdd`, `AddOrUpdate`, `Remove`, `TryRemove`, `GetProperty` and
  `TryGetProperty` and of an `Add` of two or more arguments, and the key of a collection initializer's
  `{ key, value }`;
- writes a JSON property name: the first argument of `WriteString`, `WriteNumber`, `WriteBoolean`, `WriteNull`,
  `WriteStartObject`, `WriteStartArray`, `WritePropertyName` and `WriteBase64String`;
- reads JSON text: the first argument of `ValueTextEquals` and `NameEquals`;
- names a file, a folder or a search pattern: any argument of a method of `Path`, `File` or `Directory`, and of
  `new FileInfo(...)` and `new DirectoryInfo(...)`;
- names a route (the first argument of a method named `Map...` and of `NavigateTo`) or an environment variable (the
  first argument of `Environment.GetEnvironmentVariable` and `Environment.SetEnvironmentVariable`);
- repeats it: a word literal (letters, digits and underscores, a letter or underscore first) three or more times in
  its file, outside attributes, markup's C# and the forms above. A format string of one letter and up to two digits
  (`"N0"`, `"F3"`) is no word literal.

Floating-point comparison tolerances are in `Tolerance`. The log
strings the replay compares are enums (`LogAuraType`, `LogEventType`, `CommandKind`, `EnemyRemovalReason`). Each
enum's text table (`LogAuraTypes`, `LogEventTypes`, `CommandKindText`, `EnemyRemovalReasonText`) has the log's string
of each member, and the enum's converter reads the strings from it. `ReplayScriptBuilder` writes the kinds and reasons
from `CommandKindText` and `EnemyRemovalReasonText`, and the aura and event types as the log's own text.

## Names (`name`)

A declared name has three or more letters, or two letters whose lower case is a row of
`tools/conventions-words.tsv`: the name of a local, field, parameter, `out` or pattern designation, `foreach`,
`catch` or query variable, type, delegate, method, local function, property, event, enum member or `using` alias. A
name of one letter (`x`, `_x`) or of one letter and digits (`x1`, `H10`) is a site. So are a name that starts with one
or two lower-case letters before an upper-case letter, those letters no row of the word list (`cvGap`), and the name
of a local, designation, `foreach`, `catch` or query variable or local function ending in a digit (`raw2`). The
exceptions are a `for` counter, a lambda's or anonymous method's parameter and a type parameter. A `for` counter is a
variable of a `for` header that the `for`'s incrementors name, or a local of the same block that a `for`'s
incrementors name. A row of the word list is a two-letter name, a tab and the reason the name is a word (`of`, `to`,
`is`) or a term of the game data, the logs or .NET (`id`, `hp`, `ct`, `js`). The rule reads names of one and two
letters, first segments and final digits: a three-letter name passes it (`ctx`, the name of a `SimulationContext`).

## Records in place of tuples (`tuple`)

A named `readonly record struct` or record replaces each tuple and anonymous type: a tuple type, a tuple expression,
an anonymous object creation, `ValueTuple<...>`, `Tuple<...>`, `ValueTuple.Create`, `Tuple.Create` and
`KeyValuePair.Create` (`System.Tuple.Create` too) and an `ItemN` member (`?.ItemN` too) are sites. The exceptions are a deconstruction's target and value
(`var (first, second) = pair`) and a `foreach` deconstruction (`foreach (var (key, value) in table)`). A record
in place of a tuple is nested in a class that uses it (`AuraSlots.LoggedAuraKey`) or has its own file named after
it (`FightLevels`), and a single-file script's records are in the script's file. `FellowshipSim.Core.Generators` targets netstandard2.0, and netstandard2.0 has no
`IsExternalInit` for a record's `init` accessors: a type in place of a tuple there is a `readonly struct` with a
constructor (`CatalogGenerator.KindBase`).

## Typed lookups (`string-key`)

Engine work keys every lookup, set and list by a type the compiler checks: an enum (`GemValue`, `CreatureTag`), a
`readonly record struct` ID (`AuraId`, `CooldownId`, `AuraSlots.LoggedAuraKey`), a record (`GameHeroRecord`), or a
reference to the object itself (`AuraDef`, `Ability`, `DamageOverTime`, `EnemyTarget`) or to its handle (`AuraName`,
`TallyName`, `ProcKey`). A string is a runtime value at the edge: the text of a `.simc` profile or action list, JSON,
a combat log, and UI display. The parser, binder or importer resolves each name of a profile or action list to its
typed handle once, at parse, bind or import time, and a name with no handle is a problem of its line. A
`DungeonProfile` has its affixes' `DungeonAffix` objects from construction (`DungeonAffixes`), and a `FightOptions`
its party members' `GameHeroRecord`s from the set of its `Party` (`PartyRecords`). A fight's tally rows are keyed by
`TallyName`, one object per name. An `Ability`, an `AuraDef`, a `PartyMember`, an `IncomingHitKind` and an
`EnemyGroup` have theirs from construction, an `Actor` from the first read after each set of its name, and a hit and
its group have their caller's. Engine work tests an enemy's, a hit's or an ability's name by its `TallyName`. A proc roll is keyed by its `ProcKey`, a static field of its owner. A replay's names are the log's
text: the replay resolves an unmatched logged hit's name when it deals the hit, and `HealthRecorder` resolves a logged
incoming hit's name through `RecentTallyNames`, a cache of 64 recent name instances.

`tools/conventions.cs`'s `string-key` rule counts these sites in `src/FellowshipSim.Core/` and
`src/FellowshipSim.Engine/`, outside the files of `tools/conventions-edge.tsv`:
- `Dictionary`, `IReadOnlyDictionary`, `ConcurrentDictionary`, `IDictionary`, `FrozenDictionary`,
  `ImmutableDictionary`, `SortedDictionary`, `SortedList`, `OrderedDictionary`, `ReadOnlyDictionary` and `ILookup`
  with a `string` key;
- `HashSet`, `List`, `IReadOnlyList`, `ISet`, `IReadOnlySet`, `FrozenSet`, `ImmutableHashSet`, `IList`,
  `ImmutableArray`, `IEnumerable`, `ICollection`, `IReadOnlyCollection`, `SortedSet`, `Queue`, `Stack`, `LinkedList`
  and `ImmutableList` of `string`, apart from a local `List<string>` of joined text (every read an `Add`, a `Count` or
  an argument of `string.Join` or `string.Concat`);
- `Func<string, ...>` and each `StringComparer` name;
- a `ToDictionary`, `ToHashSet`, `ToLookup`, `ToFrozenDictionary`, `ToFrozenSet`, `ToImmutableDictionary`,
  `ToImmutableHashSet`, `GroupBy`, `DistinctBy` or `CountBy` call with a key selector of a string (a literal, an
  interpolation, `nameof`, `ToString()`, `.Name`, `.Slug`, or the `.Key` of a source with a string key), or after a
  `Select` to one;
- a `string[]` field, property or record parameter that a `Contains`, `IndexOf`, `Any`, `Exists` or `BinarySearch`
  call reads by its name or as a member (`this.names`).

A row of `tools/conventions-edge.tsv` is the path of one file of Core or Engine with a `string-key` site, a tab and
the reason its strings are the edge's. `Domain/UnmodeledFeatureList.cs` is display text with its own row:
the names of a hero's customizations the engine has no model of, listed in a replay's review.

## The check

`dotnet run tools/conventions.cs -- check` is CI's check of the six rules of these conventions: the Comments job of
`.github/workflows/tests.yml` runs it after the comment lint. It reads every `.cs` and `.razor` file `git ls-files`
lists, outside `Generated/`, `obj/`, `bin/`, `node_modules/` and `.git/`. A `.razor` file's C# is its `@code` and
`@functions`, and its markup's C#: `@(...)`, an implicit expression, an `@{ }` block, `@if`, `@for`, `@foreach` and
the other statements, the value of an attribute named with `@`, and the value of a component parameter of a type
other than `string`. A file with `#if` or `#elif` is parsed with no symbol, with each symbol of its conditions, and
with all of them. The rules are `var`, `tuple`, `name`, `number`, `string-literal` and `string-key`, each with the
exceptions above, and every exception is in the tool and in this text. The check fails on a file with more sites of a
rule than `tools/convention-baseline.tsv` lists for it (0 for a file with no row), and on a row above its file's
count. The baseline has no row, so a site in any file fails the check. A parse error, a missing baseline file, and a row of `tools/conventions-edge.tsv` that
names no file of Core or Engine or exempts a file with no `string-key` site fail it too. `check --update` lowers
rows and adds none.
