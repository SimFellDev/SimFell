# Code conventions

The rules of `tools/conventions.cs`, which CI runs over every `.cs` and `.razor` file outside `Generated/`:

```
dotnet run tools/conventions.cs -- check
dotnet run tools/conventions.cs -- count --sites all
```

`count --sites` lists each site with its file and line, for a rule's name or `all`. `tools/convention-baseline.tsv` has no
row, so any site fails the check.

## `var`

A local uses `var` with one declarator, and a numeric literal has the local's type (`0.0`, `0f`, `0L`). The build enforces
it in `.cs` files (IDE0007), and the tool in `.razor` files. A `const` local, and an initializer with no type of its own
(`null`, `default`, `new()`, a collection expression, a lambda), have an explicit type.

## `number`

A numeric literal other than `0`, `1` and `-1` is a named constant. The exceptions:

- a `2` or `0.5` that halves or doubles
- a named argument (`count: 2`), an attribute's argument, an enum member's value and an interpolation's alignment
- the initializer of a `const`, a `static readonly` field or a static get-only property
- a component parameter of one literal (`<GameIcon Size="36" />`)
- the files under `tests/`

Floating-point comparison tolerances are in `Tolerance`.

## `string-literal`

A string literal is a named constant where code:

- compares it, or matches it in a pattern or `case`
- keys a lookup with it
- writes or reads it as a JSON name
- names a file, folder, route or environment variable with it
- repeats it: one word, three or more times in a file

Constant initializers and `tests/` are exceptions, as above. The log strings the replay compares are enums with a text table
(`LogEventType` and `LogEventTypes`).

## `name`

A declared name has three or more letters, or is a two-letter row of `tools/conventions-words.tsv` (a word or a term of
the game data, the logs or .NET, with its reason). A first segment of one or two lower-case letters follows the same rule
(`cvGap` is a site). A local's name has no final digit. A `for` counter, a lambda's parameter and a type parameter are
exceptions.

## `tuple`

A named `readonly record struct` or record replaces each tuple, anonymous type and `KeyValuePair.Create`. It is nested in
the class that uses it, or in its own file. Deconstruction (`var (first, second) = pair`) is an exception.
`FellowshipSim.Core.Generators` targets netstandard2.0, which has no `init` accessors: it has a `readonly struct` with a
constructor.

## `string-key`

Core and Engine key every lookup, set and list by an enum, a typed ID, a record, or the object or its handle (`AuraDef`,
`TallyName`, `ProcKey`). `Dictionary<string, ...>`, `HashSet<string>`, `List<string>`, `Func<string, ...>`, a
`StringComparer` and a string key selector are sites.

A string is a runtime value at the edge alone: profile and action-list text, JSON, a combat log and UI display. The
parser, binder or importer resolves each name to its handle once, and a name with no handle is a problem of its line. A
file at the edge has a row in `tools/conventions-edge.tsv` with its reason.
