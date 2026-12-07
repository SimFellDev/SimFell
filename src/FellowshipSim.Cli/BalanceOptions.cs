using FellowshipSim.Core;
using FellowshipSim.Engine.Balance;

namespace FellowshipSim.Cli;

public sealed record BalanceOptions(BalanceSettings Settings, IReadOnlyList<BalanceEntry> Replacements, BalanceFormat Format, string? OutputPath = null)
{
    public const int DefaultIterations = 1000;

    public static string Usage => $"""
        Usage: simfell balance [options]

        Sims the balance profile of every hero and writes the balance report: each hero's role, DPS, HPS and DTPS.

        Options:
          --iterations <n>      Fights of each hero (default {DefaultIterations:N0}). With --target-error, the most fights.
          --target-error <pct>  Ends a hero's sim once the margin of error of the mean DPS at 95% confidence is below this
                                percent of the mean (default 0: every iteration).
          --seed <n>            Seed of each hero's first fight (default {new BalanceSettings(DefaultIterations).FirstSeed}).
          --threads <n>         Most threads the fights use (default {FellowshipSim.Core.Engine.MonteCarloSimulator.DefaultDegreeOfParallelism}, 80% of the logical processors).
          --profile <Hero>=<file>
                                Profile file in place of the hero's balance profile. The file's name without its extension
                                is the profile's name in the report. Repeatable, once for each hero.
          --format <text|json|html>
                                Report format (default text). json is the BalanceReport record, and html is the report page.
          --output <file>       Writes the report to this file, and creates its folder when it does not exist (default: stdout).
          -h, --help            This text.

        Progress is on stderr. Ctrl+C cancels the run (exit code 130).
        """;

    public static BalanceOptions? Parse(IReadOnlyList<string> args)
    {
        int iterations = DefaultIterations, seed = new BalanceSettings(DefaultIterations).FirstSeed;
        int? threads = null;
        double targetError = 0;
        string? output = null;
        var format = BalanceFormat.Text;
        var replacements = new List<BalanceEntry>();
        for (int i = 0; i < args.Count; i++)
        {
            string arg = args[i];
            if (arg is "-h" or "--help") return null;
            if (!arg.StartsWith("--", StringComparison.Ordinal)) throw new CliUsageException($"Unexpected argument '{arg}'.");
            (string name, string value) = CliOptions.Option(args, ref i);
            switch (name)
            {
                case "--iterations": iterations = CliOptions.Integer(name, value, min: 1); break;
                case "--target-error": targetError = CliOptions.Percent(name, value); break;
                case "--seed": seed = CliOptions.Integer(name, value, min: int.MinValue); break;
                case "--threads": threads = CliOptions.Integer(name, value, min: 1); break;
                case "--profile": replacements.Add(Replacement(value)); break;
                case "--output": output = value; break;
                case "--format":
                    format = value switch
                    {
                        "text" => BalanceFormat.Text,
                        "json" => BalanceFormat.Json,
                        "html" => BalanceFormat.Html,
                        _ => throw new CliUsageException($"--format is text, json or html, not '{value}'."),
                    };
                    break;
                default: throw new CliUsageException($"Unknown option '{name}'.");
            }
        }
        return new BalanceOptions(new BalanceSettings(iterations, targetError, seed, threads), replacements, format, output);
    }

    private static BalanceEntry Replacement(string value)
    {
        int eq = value.IndexOf('=');
        if (eq <= 0 || eq == value.Length - 1) throw new CliUsageException($"--profile is <Hero>=<file>, not '{value}'.");
        string hero = Catalog.Heroes.Keys.FirstOrDefault(h => h.Equals(value[..eq], StringComparison.OrdinalIgnoreCase))
            ?? throw new CliUsageException($"--profile names a hero of the engine ({string.Join(", ", Catalog.Heroes.Keys.Order(StringComparer.Ordinal))}), not '{value[..eq]}'.");
        string path = Path.GetFullPath(value[(eq + 1)..]);
        if (!File.Exists(path)) throw new CliUsageException($"--profile has no file at {path}.");
        return new BalanceEntry(hero, Path.GetFileNameWithoutExtension(path), File.ReadAllText(path));
    }
}
