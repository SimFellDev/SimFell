using System.CommandLine;
using System.CommandLine.Parsing;
using System.Globalization;
using FellowshipSim.Core.Import;
using FellowshipSim.Engine.Ranking;

namespace FellowshipSim.Cli;

public sealed class RankingArguments
{
    private readonly record struct OwnedOption(Option Option, RankingKind Kind);

    private readonly SymbolResult _result;
    private readonly SimfellCommand _command;
    private readonly List<string> _errors = [];

    private RankingArguments(SymbolResult result, SimfellCommand command)
    {
        _result = result;
        _command = command;
    }

    public static IReadOnlyList<string> Errors(CommandResult result, SimfellCommand command)
    {
        var arguments = new RankingArguments(result, command);
        arguments.Read();
        return arguments._errors;
    }

    public static RankingOptions? Of(ParseResult parse) => new RankingArguments(parse.RootCommandResult, (SimfellCommand)parse.RootCommandResult.Command).Read();

    private IReadOnlyList<OwnedOption> Owned =>
    [
        new(_command.From, RankingKind.Droptimizer), new(_command.League, RankingKind.Droptimizer), new(_command.Difficulty, RankingKind.Droptimizer),
        new(_command.DropRarity, RankingKind.Droptimizer), new(_command.DropTempers, RankingKind.Droptimizer),
        new(_command.LeaveOut, RankingKind.BestInBag), new(_command.Lock, RankingKind.BestInBag), new(_command.Candidates, RankingKind.BestInBag),
        new(_command.Kinds, RankingKind.Customizations), new(_command.Rounds, RankingKind.Customizations),
    ];

    private RankingOptions? Read()
    {
        var kind = Named(_command.Rank, Enum.GetValues<RankingKind>(), CliNames.Of);
        foreach (var (option, owner) in Owned.Where(o => IsGiven(o.Option) && (kind != null || !IsGiven(_command.Rank)) && o.Kind != kind))
        {
            _errors.Add($"{option.Name} is an option of {_command.Rank.Name} {CliNames.Of(owner)}.");
        }
        if (IsGiven(_command.MaxLegendaries) && !IsGiven(_command.Rank)) _errors.Add($"{_command.MaxLegendaries.Name} is an option of a ranking, and there is no {_command.Rank.Name}.");
        if (IsGiven(_command.Focus) && !IsGiven(_command.Rank)) _errors.Add($"{_command.Focus.Name} is an option of a ranking, and there is no {_command.Rank.Name}.");
        if (Last(_command.Focus) is { } focus && !SimfellCommand.Focuses.Contains(focus, StringComparer.OrdinalIgnoreCase)) _errors.Add(Refusal(_command.Focus, SimfellCommand.Focuses, focus));
        if (IsGiven(_command.LossLimit))
        {
            if (!IsGiven(_command.Rank)) _errors.Add($"{_command.LossLimit.Name} is an option of a ranking, and there is no {_command.Rank.Name}.");
            if (Last(_command.Focus) is { } ranked && !ranked.Equals(RankingOptions.BalanceName, StringComparison.OrdinalIgnoreCase)) _errors.Add($"{_command.LossLimit.Name} is for {_command.Focus.Name} {RankingOptions.BalanceName}, not '{ranked}'.");
        }
        if (kind is not { } given) return null;
        return new RankingOptions(given, RunOf(), IsGiven(_command.From) ? Dungeons() : null, Items(),
            Tokens(_command.Lock).Select(t => Of(_command.Lock, GearSlots.All, GearSlots.Key, t)).OfType<GearSlot>().ToHashSet(),
            CustomizationsOf(), Whole(_command.Candidates), Last(_command.Focus), PercentOf(_command.LossLimit));
    }

    private double? PercentOf(Option option) => double.TryParse(Last(option), NumberStyles.Float, CultureInfo.InvariantCulture, out var percent) ? percent : null;

    private DungeonRun RunOf()
    {
        var league = IsGiven(_command.League) ? Named(_command.League, Enum.GetValues<League>(), l => l.ToString()) : DungeonRun.Default.League;
        if (league is not { } played) return DungeonRun.Default;
        var run = DungeonRun.DefaultOf(played);
        if (Last(_command.Difficulty) is { } text)
        {
            var difficulties = RunRewards.Tables[played].Difficulties;
            var found = CliNames.Find(difficulties, d => DungeonRun.DifficultyName(played, d), text) ?? CliNames.Find(difficulties, NumberOf, text);
            if (found is { } difficulty) run = run with { Difficulty = difficulty };
            else _errors.Add($"{_command.Difficulty.Name} is a difficulty of {played} ({SimfellCommand.DifficultiesOf(played)}), not '{text}'.");
        }
        if (IsGiven(_command.DropRarity))
        {
            if (!run.RaisesTheLowestSlot) _errors.Add($"{_command.DropRarity.Name} is for a {nameof(League.Casual)} run, and the run is {run.Title}: the game data has its rarities.");
            if (Named(_command.DropRarity, TopDrops.OtherRarities, r => r.ToString()) is { } rarity) run = run with { CasualRarity = rarity };
        }
        if (IsGiven(_command.From) && !run.DropsItsDungeonsItems) _errors.Add($"{_command.From.Name} is for an {nameof(League.Eternal)} run: a {run.Title} run drops the items of every dungeon.");
        return run;
    }

    private IReadOnlyList<string> Dungeons()
    {
        var names = RunRewards.DungeonLevelTypes.Keys;
        var picked = new List<string>();
        foreach (var text in Tokens(_command.From))
        {
            if (names.FirstOrDefault(n => n.Equals(text.Trim(), StringComparison.OrdinalIgnoreCase)) is { } name) picked.Add(name);
            else _errors.Add(Refusal(_command.From, names, text));
        }
        return picked;
    }

    private IReadOnlySet<int> Items()
    {
        var items = new HashSet<int>();
        foreach (var text in Tokens(_command.LeaveOut))
        {
            if (int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var item)) items.Add(item);
            else _errors.Add($"{_command.LeaveOut.Name} is an item ID, not '{text}'.");
        }
        return items;
    }

    private CustomizationOptions CustomizationsOf()
    {
        var kinds = Last(_command.Kinds) is { } list
            ? list.Split(SimfellCommand.ListSeparator, StringSplitOptions.TrimEntries).Select(t => Of(_command.Kinds, Enum.GetValues<CustomizationKind>(), CliNames.Of, t))
                .OfType<CustomizationKind>().ToHashSet()
            : CustomizationKinds.All;
        return new CustomizationOptions(kinds, MostRounds: Whole(_command.Rounds) ?? CustomizationOptions.DefaultMostRounds);
    }

    private T? Named<T>(Option option, IEnumerable<T> values, Func<T, string> nameOf) where T : struct =>
        Last(option) is { } text ? Of(option, [.. values], nameOf, text) : null;

    private T? Of<T>(Option option, IReadOnlyList<T> values, Func<T, string> nameOf, string text) where T : struct
    {
        var found = CliNames.Find(values, nameOf, text);
        if (found == null) _errors.Add(Refusal(option, values.Select(nameOf), text));
        return found;
    }

    private static string Refusal(Option option, IEnumerable<string> names, string text) => $"{option.Name} is one of {string.Join(", ", names)}, not '{text}'.";

    private int? Whole(Option option) => int.TryParse(Last(option), NumberStyles.None, CultureInfo.InvariantCulture, out var number) && number >= 1 ? number : null;

    private static string NumberOf(int number) => number.ToString(CultureInfo.InvariantCulture);

    private bool IsGiven(Option option) => _result.GetResult(option) is { Implicit: false };

    private string? Last(Option option) => Tokens(option).LastOrDefault();

    private IReadOnlyList<string> Tokens(Option option) => [.. (_result.GetResult(option)?.Tokens ?? []).Select(t => t.Value)];
}
