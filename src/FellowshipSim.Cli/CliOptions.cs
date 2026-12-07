using System.Globalization;
using System.Text.Json;
using FellowshipSim.Core.Dungeons;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Import;
using FellowshipSim.Engine;
using FellowshipSim.Engine.Replay;

namespace FellowshipSim.Cli;

public sealed record CliOptions(IReadOnlyList<string> ProfilePaths, IReadOnlyList<string> Lines, CliOutputFormat Format, string? ImportFightPath = null,
    string? Player = null, bool PrintProfile = false, string? OutputPath = null)
{
    public string ProfilePath => ProfilePaths[0];

    public async Task<(SimProfile Sim, bool CurrentPatch)> ImportAsync(string profileText, LocalSimEngine engine, CancellationToken ct = default)
    {
        var sim = Read(profileText);
        if (ImportFightPath == null) return (sim, true);
        byte[] fight = await File.ReadAllBytesAsync(ImportFightPath, ct);
        var imported = await engine.ImportFightAsync(fight, PlayerId(fight, Player!), sim.Profile, sim.Settings, ct);
        return imported.Text is { } text ? (SimProfile.Parse(text), imported.CurrentPatch ?? true) : throw new SimEngineException(imported.Problem ?? "The fight gave no profile.");
    }

    public static int PlayerId(ReadOnlyMemory<byte> wholeFight, string player)
    {
        IReadOnlyList<FightPartyMember> members;
        try
        {
            members = FightParty.Read(wholeFight).Members;
        }
        catch (Exception e) when (e is ArgumentException or JsonException)
        {
            throw new SimEngineException(e.Message, e);
        }
        var member = int.TryParse(player, NumberStyles.None, CultureInfo.InvariantCulture, out int id)
            ? members.FirstOrDefault(m => m.ActorId == id)
            : members.FirstOrDefault(m => m.Name.Equals(player, StringComparison.OrdinalIgnoreCase));
        return member?.ActorId ?? throw new CliUsageException(
            $"--player is a player of the fight, not '{player}' ({string.Join(", ", members.Select(m => $"{m.ActorId} {m.Name} the {m.Hero}"))}).");
    }

    public SimProfile Read(string profileText)
    {
        var sim = SimProfile.Parse(string.Join('\n', [profileText, .. Lines]));
        var settings = sim.Settings;
        if (!sim.SettingKeys.Contains(SimProfile.Iterations) && settings.TargetError <= 0) settings = settings with { Iterations = DefaultSettings.Iterations };
        if (!sim.SettingKeys.Contains(SimProfile.Duration) && settings.Dungeon == null) settings = settings with { DurationSeconds = DefaultSettings.DurationSeconds };
        return sim with { Settings = settings };
    }

    public string Text(string profileText)
    {
        var sim = Read(profileText);
        var lines = new List<string> { profileText };
        lines.AddRange(Lines);
        if (!sim.SettingKeys.Contains(SimProfile.Iterations)) lines.Add(Line(SimProfile.Iterations, sim.Settings.Iterations));
        if (!sim.SettingKeys.Contains(SimProfile.Duration) && sim.Settings.Dungeon == null) lines.Add(Line(SimProfile.Duration, sim.Settings.DurationSeconds));
        return string.Join('\n', lines);
    }

    public static readonly SimSettings DefaultSettings = new(Iterations: 100, DurationSeconds: 300);

    public static string Usage => $"""
        Usage: simfell --profile <file.simc> [--profile <file.simc> ...] [options]

        Runs a Monte Carlo sim of a simc profile. The action list is the profile's actions lines, and its sim settings
        (iterations=, duration=, a dungeon's lines and the rest the Sim page writes) are the defaults of the options below:
        each sim setting option is a line added at the end of the profile, and the last line of a setting is the setting.

        Two or more --profile options are a bulk sim: the profiles sim in turn, each as its own sim with the same options,
        and the result is one row for each profile with its hero, role, DPS, HPS and DTPS.

        Options:
          --profile <file>      Profile to simulate (required). A relative path is relative to the current directory.
                                Repeatable, once for each profile of a bulk sim.
          --iterations <n>      Fights (default {DefaultSettings.Iterations}). With --target-error, the most fights (default {SimProfile.DefaultTargetErrorIterations:N0}).
          --target-error <pct>  Ends the sim once the margin of error of the mean DPS at 95% confidence is below this
                                percent of the mean, checked from {DpsMoments.TargetErrorMinimumFights} fights on (default 0: every iteration).
                                A tank's sim with incoming_damage=true reads external healing required in place of DPS.
          --duration <seconds>  Length of each fight of training dummies (default {DefaultSettings.DurationSeconds.ToString(CultureInfo.InvariantCulture)}).
          --dungeon <name|file> Fights of a dungeon: a built-in one ({string.Join(", ", DefaultDungeons.Names)}) or a dungeon .simc file.
                                Its pulls set the enemies, and its time limit the longest fight. Without it, the fights are training dummies.
          --targets <n>         Training dummies in each fight (default {DefaultSettings.TargetCount}).
          --seed <n>            Seed of the first fight; fight i has seed + i (default {DefaultSettings.FirstSeed}).
          --threads <n>         Most threads the fights use (default {MonteCarloSimulator.DefaultDegreeOfParallelism}, 80% of the logical processors).
          --reactions <on|off>  A player's reaction time before the cast after a channel, as in the combat logs (default on).
                                Off, the hero casts the moment a channel ends.
          --proc-reaction <ms>  Milliseconds a proc's gain takes to reach the action list (default {DefaultSettings.ProcReactionSeconds * 1000:0}).
                                Until then, buff.<proc> reads the proc as it was before the gain. 0 shows the gain at once.
          --import-fight <file> The dungeon, party and damage pattern of a logged fight, from its whole-fight file
                                (<report>_fight<N>.raw.json, every party member's events). They replace the profile's
                                dungeon, party_member and incoming_hit lines, and the profile's character plays as --player.
                                A tank or healer hero gets the party's incoming_hit lines and incoming_damage=true.
          --player <id|name>    The player of --import-fight's fight the hero plays as: an actor ID or a name (required
                                with --import-fight).
          --print-profile       Writes the profile the sim runs to stdout, with the options' and imported lines, and runs
                                no sim.
          --format <text|json|html>
                                Result format (default text). json is the SimResult record, and a bulk sim's is the
                                BulkSimReport record. html is a bulk sim's page, with a bar chart for each stat.
          --output <file>       Writes the result to this file, in a folder created when it does not exist (default: stdout).
          -h, --help            This text.

        --import-fight, --player and --print-profile are options of one profile.

        Progress is on stderr. Ctrl+C cancels the sim (exit code 130).
        """;

    public static CliOptions? Parse(IReadOnlyList<string> args)
    {
        string? importFight = null, player = null, output = null;
        bool printProfile = false, dungeon = false;
        var profiles = new List<string>();
        var lines = new List<string>();
        var format = CliOutputFormat.Text;
        for (int i = 0; i < args.Count; i++)
        {
            string arg = args[i];
            if (arg is "-h" or "--help") return null;
            if (!arg.StartsWith("--", StringComparison.Ordinal)) throw new CliUsageException($"Unexpected argument '{arg}'.");
            if (arg == "--print-profile")
            {
                printProfile = true;
                continue;
            }

            int eq = arg.IndexOf('=');
            string name = eq < 0 ? arg : arg[..eq];
            string value = eq >= 0 ? arg[(eq + 1)..]
                : i + 1 < args.Count && !args[i + 1].StartsWith("--", StringComparison.Ordinal) ? args[++i]
                : throw new CliUsageException($"{name} needs a value.");
            switch (name)
            {
                case "--profile": profiles.Add(value); break;
                case "--iterations": lines.Add(Line(SimProfile.Iterations, Integer(name, value, min: 1))); break;
                case "--target-error": lines.Add(Line(SimProfile.TargetError, Percent(name, value))); break;
                case "--duration": lines.Add(Line(SimProfile.Duration, Seconds(name, value))); break;
                case "--dungeon":
                    lines.Add(Dungeon(value).Format());
                    dungeon = true;
                    break;
                case "--import-fight": importFight = value; break;
                case "--player": player = value; break;
                case "--targets": lines.Add(Line(SimProfile.Targets, Integer(name, value, min: 1))); break;
                case "--seed": lines.Add(Line(SimProfile.Seed, Integer(name, value, min: int.MinValue))); break;
                case "--threads": lines.Add(Line(SimProfile.Threads, Integer(name, value, min: 1))); break;
                case "--reactions":
                {
                    bool reactions = value switch
                    {
                        "on" => true,
                        "off" => false,
                        _ => throw new CliUsageException($"--reactions is on or off, not '{value}'."),
                    };
                    lines.Add($"{SimProfile.ReactionDelays}={(reactions ? "true" : "false")}");
                    break;
                }
                case "--proc-reaction": lines.Add(Line(SimProfile.ProcReaction, Milliseconds(name, value) / 1000)); break;
                case "--format":
                    format = value switch
                    {
                        "text" => CliOutputFormat.Text,
                        "json" => CliOutputFormat.Json,
                        "html" => CliOutputFormat.Html,
                        _ => throw new CliUsageException($"--format is text, json or html, not '{value}'."),
                    };
                    break;
                case "--output": output = value; break;
                default: throw new CliUsageException($"Unknown option '{name}'.");
            }
        }
        if (profiles.Count == 0 || profiles.Any(string.IsNullOrWhiteSpace)) throw new CliUsageException("--profile is required.");
        if (importFight != null && player == null) throw new CliUsageException("--import-fight needs --player: the player of the fight the hero plays as.");
        if (player != null && importFight == null) throw new CliUsageException("--player is a player of --import-fight's fight, and there is no --import-fight.");
        if (importFight != null && dungeon) throw new CliUsageException("--dungeon and --import-fight both set the dungeon: give one of them.");
        if (profiles.Count > 1 && importFight != null) throw new CliUsageException($"--import-fight is a fight for one profile, and there are {profiles.Count} --profile options.");
        if (profiles.Count > 1 && printProfile) throw new CliUsageException($"--print-profile writes one profile, and there are {profiles.Count} --profile options.");
        if (profiles.Count == 1 && format == CliOutputFormat.Html) throw new CliUsageException("--format html is the page of a bulk sim: give two or more --profile options.");
        return new CliOptions(profiles, lines, format, importFight, player, printProfile, output);
    }

    private static string Line(string key, double value) => $"{key}={value.ToString(CultureInfo.InvariantCulture)}";

    private static DungeonProfile Dungeon(string value)
    {
        try
        {
            var dungeon = DefaultDungeons.Read(value) is { } builtIn ? DungeonProfile.Parse(builtIn) : DungeonProfile.Load(value);
            return dungeon.Problem() is { } problem ? throw new CliUsageException(problem) : dungeon;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or FormatException)
        {
            throw new CliUsageException($"--dungeon is a built-in dungeon or a dungeon file: {e.Message}");
        }
    }

    private static int Integer(string name, string value, int min) =>
        int.TryParse(value, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int n) && n >= min
            ? n
            : throw new CliUsageException(min == int.MinValue ? $"{name} is a whole number, not '{value}'." : $"{name} is a whole number of at least {min}, not '{value}'.");

    private static double Milliseconds(string name, string value) =>
        double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out double ms) && ms >= 0 && double.IsFinite(ms)
            ? ms
            : throw new CliUsageException($"{name} is a number of milliseconds of at least 0, not '{value}'.");

    private static double Percent(string name, string value) =>
        double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out double p) && p >= 0 && double.IsFinite(p)
            ? p
            : throw new CliUsageException($"{name} is a percent of at least 0, not '{value}'.");

    private static double Seconds(string name, string value) =>
        double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out double s) && s > 0 && double.IsFinite(s)
            ? s
            : throw new CliUsageException($"{name} is a number of seconds above 0, not '{value}'.");
}
