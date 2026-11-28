using System.Globalization;
using System.Text.Json;
using FellowshipSim.Core.Dungeons;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Import;
using FellowshipSim.Engine;
using FellowshipSim.Engine.Replay;

namespace FellowshipSim.Cli;

/// <summary>
/// The <c>simfell</c> command line: the profile file, the sim's fights and the output format. Each sim option is a
/// profile line (<see cref="Lines"/>), added at the end of the profile so it replaces the profile's own line.
/// <see cref="ImportFightPath"/> is a whole-fight file whose dungeon, party and damage pattern replace the profile's, with
/// the hero as <see cref="Player"/> (<see cref="ImportAsync"/>). <see cref="PrintProfile"/> writes the profile in place of a
/// sim.
/// </summary>
public sealed record CliOptions(string ProfilePath, IReadOnlyList<string> Lines, CliOutputFormat Format, string? ImportFightPath = null,
    string? Player = null, bool PrintProfile = false)
{
    /// <summary>
    /// The sim of <paramref name="profileText"/> (<see cref="Read"/>), with the dungeon, party and damage pattern of
    /// <see cref="ImportFightPath"/>'s fight as <see cref="Player"/> when the command line names one
    /// (<see cref="LocalSimEngine.ImportFightAsync(ReadOnlyMemory{byte}, int, SimcProfile, SimSettings, CancellationToken)"/>),
    /// and <c>CurrentPatch</c>: true for a fight of the patch the engine models, and true without an import.
    /// </summary>
    /// <exception cref="FormatException">The profile does not parse.</exception>
    /// <exception cref="CliUsageException">The fight has no player <see cref="Player"/>.</exception>
    /// <exception cref="SimEngineException">The fight's import has a problem.</exception>
    public async Task<(SimProfile Sim, bool CurrentPatch)> ImportAsync(string profileText, LocalSimEngine engine, CancellationToken ct = default)
    {
        var sim = Read(profileText);
        if (ImportFightPath == null) return (sim, true);
        byte[] fight = await File.ReadAllBytesAsync(ImportFightPath, ct);
        var imported = await engine.ImportFightAsync(fight, PlayerId(fight, Player!), sim.Profile, sim.Settings, ct);
        return imported.Text is { } text ? (SimProfile.Parse(text), imported.CurrentPatch ?? true) : throw new SimEngineException(imported.Problem ?? "The fight gave no profile.");
    }

    /// <summary>
    /// The actor ID of <paramref name="player"/> in a whole-fight file's UTF-8 JSON: a member's actor ID, or a member's name
    /// in any case (the first, for a name two members have).
    /// </summary>
    /// <exception cref="CliUsageException">No member of the fight has that ID or name.</exception>
    /// <exception cref="SimEngineException">The file has no party to read.</exception>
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

    /// <summary>
    /// The sim of <paramref name="profileText"/> with <see cref="Lines"/> at its end. Iterations and a training dummy
    /// fight's length that neither sets are <see cref="DefaultSettings"/>', and a sim to a target error with no iterations
    /// has <see cref="SimProfile.DefaultTargetErrorIterations"/> as its most fights.
    /// </summary>
    /// <exception cref="FormatException">The profile does not parse.</exception>
    public SimProfile Read(string profileText)
    {
        var sim = SimProfile.Parse(string.Join('\n', [profileText, .. Lines]));
        var settings = sim.Settings;
        // A sim to a target error with no iterations has the profile's most fights.
        if (!sim.SettingKeys.Contains(SimProfile.Iterations) && settings.TargetError <= 0) settings = settings with { Iterations = DefaultSettings.Iterations };
        if (!sim.SettingKeys.Contains(SimProfile.Duration) && settings.Dungeon == null) settings = settings with { DurationSeconds = DefaultSettings.DurationSeconds };
        return sim with { Settings = settings };
    }

    /// <summary>
    /// Settings of a command line naming none. Iterations are <see cref="MonteCarloSimulator.Run"/>'s default and the
    /// duration is the benchmarks' Monte Carlo fight; targets, seed and threads are <see cref="SimSettings"/>'s defaults.
    /// </summary>
    public static readonly SimSettings DefaultSettings = new(Iterations: 100, DurationSeconds: 300);

    public static string Usage => $"""
        Usage: simfell --profile <file.simc> [options]

        Runs a Monte Carlo sim of a simc profile. The action list is the profile's actions lines, and its sim settings
        (iterations=, duration=, a dungeon's lines and the rest the Sim page writes) are the defaults of the options below:
        each sim setting option is a line added at the end of the profile, and the last line of a setting is the setting.

        Options:
          --profile <file>      Profile to simulate (required). A relative path is relative to the current directory.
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
          --format <text|json>  Result format on stdout (default text). json is the SimResult record.
          -h, --help            This text.

        Progress is on stderr. Ctrl+C cancels the sim (exit code 130).
        """;

    /// <summary>The options in <paramref name="args"/>, or null for <c>--help</c>.</summary>
    /// <exception cref="CliUsageException">An unknown option, a missing or malformed value, or no <c>--profile</c>.</exception>
    public static CliOptions? Parse(IReadOnlyList<string> args)
    {
        string? profile = null, importFight = null, player = null;
        bool printProfile = false, dungeon = false;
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
                case "--profile": profile = value; break;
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
                        _ => throw new CliUsageException($"--format is text or json, not '{value}'."),
                    };
                    break;
                default: throw new CliUsageException($"Unknown option '{name}'.");
            }
        }
        if (string.IsNullOrWhiteSpace(profile)) throw new CliUsageException("--profile is required.");
        if (importFight != null && player == null) throw new CliUsageException("--import-fight needs --player: the player of the fight the hero plays as.");
        if (player != null && importFight == null) throw new CliUsageException("--player is a player of --import-fight's fight, and there is no --import-fight.");
        if (importFight != null && dungeon) throw new CliUsageException("--dungeon and --import-fight both set the dungeon: give one of them.");
        return new CliOptions(profile, lines, format, importFight, player, printProfile);
    }

    private static string Line(string key, double value) => $"{key}={value.ToString(CultureInfo.InvariantCulture)}";

    // The built-in dungeon of that name, or the dungeon in that file.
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
