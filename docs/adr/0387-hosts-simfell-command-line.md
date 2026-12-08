# 0387. simfell's command line is a System.CommandLine root command

Status: Accepted

## Context

- System.CommandLine 3.0.0 has a `net10.0` assembly with no package dependency.
- A `RootCommand` has a help option (`-h`, `--help`, `-?`).
- With `ParserConfiguration.ResponseFileTokenReplacer` `null`, a token starting with `@` is a value.
- A token in square brackets before the first option (`[name]`) is a `TokenType.Directive` token of
  `ParseResult.Tokens`.
- The library's `ParseErrorAction` writes each `ParseError` to the error writer, and its typo suggestions and the help
  to the output writer, and returns 1. A typo suggestion compares every unmatched token with the option names, an
  option's value included (`'5' was not matched. Did you mean one of the following? -h`).
- The library's number parsers read a value in the machine's culture. A profile's numbers are in the invariant culture.
- An option of one value given twice is a parse error. With `AllowMultipleArgumentsPerToken` its last value is its
  value, and the arity check counts the option's values over all its names.
- The library's messages and help headings have translations in satellite assemblies.
- An async action's `CancellationToken` cancels on Ctrl+C (SIGINT) and on SIGTERM.
- The help of an option is its name, its `HelpName`, its `Description` and its default value.
- `simfell`'s stdout is its result (ADR 0253).

## Decision

- **Command.** `SimfellCommand` is a `RootCommand` with a typed `Option<T>` property for each of `simfell`'s options.
  Its options are these and the help option. `Program.cs` sets its action, parses `args` with it and
  `SimfellCommand.ParserConfiguration`, and invokes the `ParseResult`. The configuration has
  `ResponseFileTokenReplacer` `null`, so `--profile @x.simc` is the file `@x.simc`.
- **Help.** The help is the library's. `SimfellCommand.Summary` is the command's description, and each option has its
  `Description` and its `HelpName`. `--format` has its default value from `DefaultValueFactory`. A sim setting option's
  default is the profile's line, so its description has the value of a profile with no line for it (`default 100`).
- **Values.** Each number option has a `CustomParser` (`Whole`, `Number`) reading the value in the invariant culture
  under the option's rule, so `--duration 90.5` is 90.5 seconds on every machine, and a refused value has SimFell's
  message (`--iterations is a whole number of at least 1, not 'abc'.`). `--dungeon`'s parser (`ReadDungeon`) reads a
  built-in dungeon or a dungeon file into a `DungeonProfile`. `--format` and `--reactions` have their values from
  `AcceptOnlyFromAmong`, and `--format`'s are the names of `CliOutputFormat` in lower case.
- **Repeats.** `--profile` has an arity of one or more, one value for each `--profile`. Every other option with a value
  has `AllowMultipleArgumentsPerToken`, so a repeated option has its last value, as the last line of a setting is the
  setting. A validator on each option refuses a repeated name with no value after it (`--profile needs a value.`),
  because the arity check passes it when another of the option's names has a value.
- **Rules between options.** The command's validator (`SimfellCommand.Check`) has the rules between `--import-fight`,
  `--player`, `--dungeon`, `--print-profile` and the count of `--profile` options, each with SimFell's message. A
  command line has a message for every rule it breaks.
- **Lines.** `SimfellCommand.Lines` has a profile line for each sim setting option given, in the options' order.
  `CliOptions.Of` reads a `ParseResult` into the `CliOptions` record.
- **Usage errors.** A parse with errors has the library's `ParseErrorAction`. `Program.cs` sets its `ShowHelp` and
  `ShowTypoCorrections` to false and invokes it, so stderr has the errors and stdout stays the result's. Then it writes
  `Run simfell --help for the options.` to stderr and exits with 2. An unknown option, a missing value, a missing
  `--profile` and a value outside `--format`'s or `--reactions`' have the library's wording.
  A directive token is a usage error with the library's wording of an unrecognised argument
  (`Unrecognized command or argument '[name]'.`): `SimfellCommand.DirectiveErrors` has the message of each, because a
  parse has no `ParseError` for a directive token of a command with an empty `Directives` list. `Program.cs` writes them
  to stderr before the parse's errors and exits with 2, and a parse with the help option writes the help.
  `CliOptions.PlayerId` throws `CliUsageException` for a `--player` outside the fight, because the fight's file alone has
  its players, and `Program.cs` exits with 2 for it.
- **Cancellation.** The command's action is async and takes the library's `CancellationToken`. `Program.cs` gives it to
  each profile's read, the fight's import and each sim, and a cancelled run exits with 130.
- **Writers.** The action writes the result to `InvocationConfiguration.Output` and progress and errors to
  `InvocationConfiguration.Error`, the writers of the library's help and parse errors.
- **Language.** `FellowshipSim.Cli.csproj` sets `SatelliteResourceLanguages` to `en`, so the library's messages and
  help headings are in English with SimFell's own.

## Code

- `src/FellowshipSim.Cli/FellowshipSim.Cli.csproj`
- `src/FellowshipSim.Cli/SimfellCommand.cs`: `SimfellCommand.Summary`, `SimfellCommand.Formats`,
  `SimfellCommand.ParserConfiguration`, `SimfellCommand.DirectiveErrors`, `SimfellCommand.Lines`, `SimfellCommand.Check`,
  `SimfellCommand.Whole`, `SimfellCommand.Number`, `SimfellCommand.ReadDungeon`
- `src/FellowshipSim.Cli/CliOptions.cs`: `CliOptions.Of`, `CliOptions.PlayerId`
- `src/FellowshipSim.Cli/CliUsageException.cs`: `CliUsageException`
- `src/FellowshipSim.Cli/Program.cs`
- `tests/FellowshipSim.Tests/SimfellCommandTests.cs`: `SimfellCommandTests`
- `tests/FellowshipSim.Tests/CliOptionsTests.cs`: `CliOptionsTests`
- `tests/FellowshipSim.Tests/CliProgramTests.cs`: `CliProgramTests`
