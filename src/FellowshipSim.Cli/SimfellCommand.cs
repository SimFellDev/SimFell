using System.CommandLine;
using System.CommandLine.Parsing;
using System.Globalization;
using FellowshipSim.Core.Dungeons;
using FellowshipSim.Core.Engine;
using FellowshipSim.Engine;

namespace FellowshipSim.Cli;

public sealed class SimfellCommand : RootCommand
{
    public const string On = "on", Off = "off";
    private const string FileHelpName = "file";

    public const string Summary = """
        Runs a Monte Carlo sim of a simc profile. The action list is the profile's actions lines, and its sim settings (iterations=, duration=, a dungeon's lines and the rest the Sim page writes) are the defaults of the options below: each sim setting option is a line added at the end of the profile, and the last line of a setting is the setting.

        Two or more --profile options sim the profiles in turn, each as its own sim with the same options. Their result is one row for each profile with its hero, role, DPS, HPS and DTPS.

        --import-fight, --player and --print-profile are options of one profile.

        Progress is on stderr. Ctrl+C cancels the sim (exit code 130).
        """;

    public static IReadOnlyList<string> Formats { get; } = [.. Enum.GetValues<CliOutputFormat>().Select(NameOf)];

    public static ParserConfiguration ParserConfiguration { get; } = new() { ResponseFileTokenReplacer = null };

    public Option<string[]> Profile { get; } = new("--profile")
    {
        Description = "Profile to simulate. A relative path is relative to the current directory. Repeatable, once for each profile.",
        HelpName = FileHelpName,
        Required = true,
        Arity = ArgumentArity.OneOrMore,
    };

    public Option<int?> Iterations { get; } = new("--iterations")
    {
        Description = $"Fights (default {CliOptions.DefaultSettings.Iterations}). With --target-error, the most fights (default {SimProfile.DefaultTargetErrorIterations.ToString("N0", CultureInfo.InvariantCulture)}).",
        HelpName = "n",
        CustomParser = Whole(min: 1),
        AllowMultipleArgumentsPerToken = true,
    };

    public Option<double?> TargetError { get; } = new("--target-error")
    {
        Description = $"Ends the sim once the margin of error of the mean DPS at 95% confidence is below this percent of the mean, checked from {DpsMoments.TargetErrorMinimumFights} fights on (default 0: every iteration). A tank's sim with incoming_damage=true reads external healing required in place of DPS.",
        HelpName = "pct",
        CustomParser = Number(p => p >= 0, "a percent of at least 0"),
        AllowMultipleArgumentsPerToken = true,
    };

    public Option<double?> Duration { get; } = new("--duration")
    {
        Description = $"Length of each fight of training dummies (default {CliOptions.DefaultSettings.DurationSeconds.ToString(CultureInfo.InvariantCulture)}).",
        HelpName = "seconds",
        CustomParser = Number(s => s > 0, "a number of seconds above 0"),
        AllowMultipleArgumentsPerToken = true,
    };

    public Option<DungeonProfile?> Dungeon { get; } = new("--dungeon")
    {
        Description = $"Fights of a dungeon: a built-in one ({string.Join(", ", DefaultDungeons.Names)}) or a dungeon .simc file. Its pulls set the enemies, and its time limit the longest fight. Without it, the fights are training dummies.",
        HelpName = "name|file",
        CustomParser = ReadDungeon,
        AllowMultipleArgumentsPerToken = true,
    };

    public Option<int?> Targets { get; } = new("--targets")
    {
        Description = $"Training dummies in each fight (default {CliOptions.DefaultSettings.TargetCount}).",
        HelpName = "n",
        CustomParser = Whole(min: 1),
        AllowMultipleArgumentsPerToken = true,
    };

    public Option<int?> Seed { get; } = new("--seed")
    {
        Description = $"Seed of the first fight; fight i has seed + i (default {CliOptions.DefaultSettings.FirstSeed}).",
        HelpName = "n",
        CustomParser = Whole(min: int.MinValue),
        AllowMultipleArgumentsPerToken = true,
    };

    public Option<int?> Threads { get; } = new("--threads")
    {
        Description = $"Most threads the fights use (default {MonteCarloSimulator.DefaultDegreeOfParallelism}, 80% of the logical processors).",
        HelpName = "n",
        CustomParser = Whole(min: 1),
        AllowMultipleArgumentsPerToken = true,
    };

    public Option<string?> Reactions { get; } = new("--reactions")
    {
        Description = $"A player's reaction time before the cast after a channel, as in the combat logs (default {On}). Off, the hero casts the moment a channel ends.",
        HelpName = $"{On}|{Off}",
        AllowMultipleArgumentsPerToken = true,
    };

    public Option<double?> ProcReaction { get; } = new("--proc-reaction")
    {
        Description = $"Milliseconds a proc's gain takes to reach the action list (default {CliOptions.DefaultSettings.ProcReactionSeconds * SimTime.MillisecondsPerSecond:0}). Until then, buff.<proc> reads the proc as it was before the gain. 0 shows the gain at once.",
        HelpName = "ms",
        CustomParser = Number(ms => ms >= 0, "a number of milliseconds of at least 0"),
        AllowMultipleArgumentsPerToken = true,
    };

    public Option<string?> ImportFight { get; } = new("--import-fight")
    {
        Description = "The dungeon, party and damage pattern of a logged fight, from its whole-fight file (<report>_fight<N>.raw.json, every party member's events). They replace the profile's dungeon, party_member and incoming_hit lines, and the profile's character plays as --player. A tank or healer hero gets the party's incoming_hit lines and incoming_damage=true.",
        HelpName = FileHelpName,
        AllowMultipleArgumentsPerToken = true,
    };

    public Option<string?> Player { get; } = new("--player")
    {
        Description = "The player of --import-fight's fight the hero plays as: an actor ID or a name (required with --import-fight).",
        HelpName = "id|name",
        AllowMultipleArgumentsPerToken = true,
    };

    public Option<bool> PrintProfile { get; } = new("--print-profile")
    {
        Description = "Writes the profile the sim runs to stdout, with the options' and imported lines, and runs no sim.",
        Arity = ArgumentArity.Zero,
    };

    public Option<string> Format { get; } = new("--format")
    {
        Description = $"Result format. {NameOf(CliOutputFormat.Json)} is the SimResult record of one profile and the SimProfileReport record of two or more. {NameOf(CliOutputFormat.Html)} is a page with a row for each profile and a bar chart for each stat.",
        HelpName = string.Join('|', Formats),
        DefaultValueFactory = _ => NameOf(CliOutputFormat.Text),
        AllowMultipleArgumentsPerToken = true,
    };

    public Option<string?> Output { get; } = new("--output")
    {
        Description = "Writes the result to this file, in a folder created when it does not exist (default: stdout).",
        HelpName = FileHelpName,
        AllowMultipleArgumentsPerToken = true,
    };

    public SimfellCommand() : base(Summary)
    {
        Options.Remove(Options.OfType<VersionOption>().Single());
        Directives.Clear();
        Profile.Validators.Add(result =>
        {
            if (result.Tokens.Any(t => string.IsNullOrWhiteSpace(t.Value))) result.AddError("--profile is required.");
        });
        Reactions.AcceptOnlyFromAmong(On, Off);
        Format.AcceptOnlyFromAmong([.. Formats]);
        foreach (var option in new Option[]
                 {
                     Profile, Iterations, TargetError, Duration, Dungeon, Targets, Seed, Threads, Reactions, ProcReaction, ImportFight, Player, PrintProfile, Format, Output,
                 })
        {
            option.Validators.Add(result =>
            {
                if (result.Tokens.Count > 0 && result.Tokens.Count < result.IdentifierTokenCount) result.AddError($"{option.Name} needs a value.");
            });
            Options.Add(option);
        }
        Validators.Add(Check);
    }

    public static string NameOf(CliOutputFormat format) => format.ToString().ToLowerInvariant();

    public static IEnumerable<string> DirectiveErrors(ParseResult parse) =>
        parse.Tokens.Where(t => t.Type == TokenType.Directive).Select(t => $"Unrecognized command or argument '{t.Value}'.");

    public IEnumerable<string> Lines(ParseResult parse)
    {
        if (parse.GetValue(Iterations) is { } iterations) yield return CliOptions.Line(SimProfile.Iterations, iterations);
        if (parse.GetValue(TargetError) is { } targetError) yield return CliOptions.Line(SimProfile.TargetError, targetError);
        if (parse.GetValue(Duration) is { } duration) yield return CliOptions.Line(SimProfile.Duration, duration);
        if (parse.GetValue(Dungeon) is { } dungeon) yield return dungeon.Format();
        if (parse.GetValue(Targets) is { } targets) yield return CliOptions.Line(SimProfile.Targets, targets);
        if (parse.GetValue(Seed) is { } seed) yield return CliOptions.Line(SimProfile.Seed, seed);
        if (parse.GetValue(Threads) is { } threads) yield return CliOptions.Line(SimProfile.Threads, threads);
        if (parse.GetValue(Reactions) is { } reactions) yield return $"{SimProfile.ReactionDelays}={(reactions == On ? "true" : "false")}";
        if (parse.GetValue(ProcReaction) is { } milliseconds) yield return CliOptions.Line(SimProfile.ProcReaction, milliseconds / SimTime.MillisecondsPerSecond);
    }

    private void Check(CommandResult result)
    {
        var profiles = result.GetResult(Profile)?.Tokens.Count ?? 0;
        var importFight = result.GetResult(ImportFight) != null;
        var player = result.GetResult(Player) != null;
        if (importFight && !player) result.AddError("--import-fight needs --player: the player of the fight the hero plays as.");
        if (player && !importFight) result.AddError("--player is a player of --import-fight's fight, and there is no --import-fight.");
        if (importFight && result.GetResult(Dungeon) != null) result.AddError("--dungeon and --import-fight both set the dungeon: give one of them.");
        if (profiles > 1 && importFight) result.AddError($"--import-fight is a fight for one profile, and there are {profiles} --profile options.");
        if (profiles > 1 && result.GetResult(PrintProfile) != null) result.AddError($"--print-profile writes one profile, and there are {profiles} --profile options.");
    }

    private static Func<ArgumentResult, int?> Whole(int min) => result =>
        int.TryParse(Value(result), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var number) && number >= min
            ? number
            : Refused<int>(result, min == int.MinValue ? "a whole number" : $"a whole number of at least {min}");

    private static Func<ArgumentResult, double?> Number(Func<double, bool> allowed, string rule) => result =>
        double.TryParse(Value(result), NumberStyles.Float, CultureInfo.InvariantCulture, out var number) && double.IsFinite(number) && allowed(number)
            ? number
            : Refused<double>(result, rule);

    private static DungeonProfile? ReadDungeon(ArgumentResult result)
    {
        try
        {
            var dungeon = DefaultDungeons.Read(Value(result)) is { } builtIn ? DungeonProfile.Parse(builtIn) : DungeonProfile.Load(Value(result));
            if (dungeon.Problem() is not { } problem) return dungeon;
            result.AddError(problem);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or FormatException)
        {
            result.AddError($"--dungeon is a built-in dungeon or a dungeon file: {exception.Message}");
        }
        return null;
    }

    private static string Value(ArgumentResult result) => result.Tokens[^1].Value;

    private static T? Refused<T>(ArgumentResult result, string rule) where T : struct
    {
        result.AddError($"{((OptionResult)result.Parent!).Option.Name} is {rule}, not '{Value(result)}'.");
        return null;
    }
}
