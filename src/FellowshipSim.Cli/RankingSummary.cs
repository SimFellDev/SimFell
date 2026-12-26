using System.Globalization;
using System.Text;
using FellowshipSim.Engine.Ranking;

namespace FellowshipSim.Cli;

public static class RankingSummary
{
    private const string AsciiMinus = "-", AsciiTimes = "x";

    private const string MarginTitle = "Margin";

    private readonly record struct Column(string Title, bool Number = false);

    private static readonly IReadOnlyList<Column> DungeonColumns = [new("Dungeon"), new("Expected gain", true), new("Chance of a gain", true), new("Rolls", true), new("")];

    private static readonly IReadOnlyList<Column> DropColumns =
        [new("#", true), new("Item"), new("Slot"), new("Gain", true), new(MarginTitle, true), new("Verdict"), new(RankingView.StageTitle), new("Drop"), new("Replaces")];

    private static readonly IReadOnlyList<Column> BagColumns =
        [new("#", true), new("Changed pieces"), new("Gain", true), new(MarginTitle, true), new(RankingView.FromBestTitle, true), new("Verdict"), new(RankingView.StageTitle), new("Detail")];

    private static readonly IReadOnlyList<Column> StepColumns =
        [new("#", true), new("Removed"), new("Added"), new("Gain", true), new(MarginTitle, true), new("Cost")];

    public static string Format(RankedBuild ranked)
    {
        var ranking = ranked.Ranking;
        var view = new RankingView(ranking, ranked.Base.Build, CultureInfo.InvariantCulture);
        var text = new StringBuilder();
        text.AppendLine($"{RankingKinds.Title(ranking.Kind)}: {ranked.Base.Build.Name} ({ranked.Base.Build.Hero})");
        text.AppendLine($"{RankingView.BaseLabel}: {view.BaseText} {view.BaseMarginText}");
        if (view.FocusText is { } focus) text.AppendLine(focus);
        if (ranking.Drops != null) text.AppendLine(view.DropsText);
        if (view.BagText is { } bag) text.AppendLine(bag);
        foreach (var note in ranking.Notes) text.AppendLine(note);
        text.AppendLine();
        if (ranking.Customizations is { } changes) WriteChanges(text, view, changes);
        else WriteRows(text, view);
        if (!view.IsCustomizations)
        {
            text.AppendLine();
            foreach (var stage in view.StageTexts) text.AppendLine(stage);
        }
        if (ranking.Details is { } run) text.AppendLine().AppendLine($"Time taken: {view.TimeText(run.Seconds)}. Engine version: {run.EngineVersion}.");
        if (ranking.Settings.Seeds is { } seeds) text.AppendLine().AppendLine(TextSummary.SeedLine(seeds.Run));
        return text.Replace(RankingView.MinusSign, AsciiMinus).Replace(CustomizationNames.TimesSign, AsciiTimes).ToString();
    }

    private static void WriteRows(StringBuilder text, RankingView view)
    {
        if (view.Ranking.Drops != null)
        {
            WriteTable(text, DungeonColumns, view.Groups(RankingGrouping.Dungeon).Select(g => g.Gain).OfType<DungeonGain>()
                .Select(IReadOnlyList<string> (g) => [g.Name, view.ExpectedGainText(g), view.ChanceText(g), view.NumberText(g.Rolls.Total), view.NotOfferedText(g) ?? ""]));
            text.AppendLine();
        }
        if (view.IsBag && view.Best == null) text.AppendLine(view.WornIsBestText);
        if (view.EveryGainIsOverText is { } over) text.AppendLine(over);
        WriteTable(text, WithOtherGains(view, view.IsBag ? BagColumns : DropColumns), RowsOf(view));
        text.AppendLine();
        text.AppendLine($"Better: {view.BetterText}");
        text.AppendLine($"{view.TiesLabel}: {view.Ties}");
        if (view.LeftOutText is { } leftOut) text.AppendLine(leftOut);
        if (view.Ranking.Drops != null) text.AppendLine(RankingView.AssumptionsText);
    }

    private static IReadOnlyList<IReadOnlyList<string>> RowsOf(RankingView view)
    {
        var at = view.Best == null && view.IsBag ? 0 : view.PlaceOfCurrentBuildIn(view.Lines);
        var rows = view.Lines.Select(l => view.IsBag ? BagCells(view, l) : DropCells(view, l)).ToList();
        if (view.Lines.FirstOrDefault(l => l.OverTheLimit != null) is { } firstOver) rows.Insert(firstOver.Place - 1, RowOf(view.OverTheLimitTitle, _ => ""));
        rows.Insert(at, RowOf(RankingView.BaseLabel, column => column.Title == RankingView.FromBestTitle && view.FromBest(view.Base) is { } behind ? view.GainText(behind) : ""));
        return rows;

        IReadOnlyList<string> RowOf(string title, Func<Column, string> cell) =>
            [.. WithOtherGains(view, view.IsBag ? BagColumns : DropColumns).Select((column, i) => i switch { 0 => TextSummary.Empty, 1 => title, _ => cell(column) })];
    }

    private static string StageOf(RankingView view, RankingLine line) => view.StageOf(line.Result)?.Name ?? "";

    private static IReadOnlyList<Column> WithOtherGains(RankingView view, IReadOnlyList<Column> columns)
    {
        var after = columns.Index().Single(c => c.Item.Title == MarginTitle).Index + 1;
        return [.. columns.Take(after), .. view.Focus.OtherMeasures.SelectMany(OtherColumns), .. columns.Skip(after)];
    }

    private static IReadOnlyList<Column> OtherColumns(RankMeasure measure) => [new($"{RankFocus.UnitOf(measure)} gain", true), new(MarginTitle, true)];

    private static IEnumerable<string> OtherGains(RankingView view, Func<RankMeasure, RankGain?> gainOf) =>
        view.Focus.OtherMeasures.SelectMany(IEnumerable<string> (m) => gainOf(m) is { } gain ? [view.GainText(gain), view.MarginText(gain)] : ["", ""]);

    private static IReadOnlyList<string> DropCells(RankingView view, RankingLine line) =>
    [
        view.NumberText(line.Place), line.Row.Label, view.SlotsText(line), view.GainText(line.Result), view.MarginText(line.Result),
        .. OtherGains(view, m => view.GainOf(line.Result, m)), VerdictOf(view, line), StageOf(view, line), DetailOf(view, line), string.Join("; ", line.Pieces.Select(view.ReplacedText)),
    ];

    private static IReadOnlyList<string> BagCells(RankingView view, RankingLine line) =>
    [
        view.NumberText(line.Place), string.Join("; ", line.Pieces.Select(p => $"{view.ItemOf(p)?.Name} ({view.PieceText(p)})")), view.GainText(line.Result),
        view.MarginText(line.Result), .. OtherGains(view, m => view.GainOf(line.Result, m)), view.FromBest(line.Result) is { } behind ? view.GainText(behind) : "",
        VerdictOf(view, line), StageOf(view, line), DetailOf(view, line),
    ];

    private static string VerdictOf(RankingView view, RankingLine line) => string.Join(", ", new[]
    {
        view.VerdictText(line.Result),
        line.TiesTheBest && view.Best != null ? RankingView.TieText.ToLowerInvariant() : null,
        view.LossText(line),
    }.OfType<string>());

    private static string DetailOf(RankingView view, RankingLine line) => string.Join(". ", view.ChangeTexts(line.Row).Prepend(line.Row.Detail));

    private static void WriteChanges(StringBuilder text, RankingView view, CustomizationSteps changes)
    {
        if (changes.Steps.Count == 0)
        {
            text.AppendLine(view.NothingChangedText);
        }
        else
        {
            WriteTable(text, WithOtherGains(view, StepColumns), changes.Steps.Select(IReadOnlyList<string> (step, i) =>
            [
                view.NumberText(i + 1), NamesOf(view, step.Difference.Removed), NamesOf(view, step.Difference.Added), view.GainText(step), view.MarginText(step),
                .. OtherGains(view, m => view.GainOf(step, m)),
                view.CostText(step) ?? $"{RankingView.RandomRerollText}, {RankingView.RerollText(step.Reroll)}",
            ]));
            text.AppendLine();
        }
        if (view.Best is { } best)
        {
            text.AppendLine($"Whole gain: {view.GainText(best.Result)} ± {view.MarginText(best.Result)}, {view.VerdictText(best.Result)}{string.Concat(view.Focus.OtherMeasures.Select(m => view.GainOf(best.Result, m) is { } gain ? $", {RankFocus.UnitOf(m)} gain {view.GainText(gain)} ± {view.MarginText(gain)}" : ""))}{(view.LossText(best) is { } loss ? $", {loss}" : "")}");
            text.AppendLine($"Cost: {view.CostText(changes.Cost)}{(changes.Rerolls > 0 ? $", without {changes.Rerolls} random {(changes.Rerolls == 1 ? "reroll" : "rerolls")}" : "")}");
        }
        text.AppendLine(view.RoundsText);
    }

    private static string NamesOf(RankingView view, IReadOnlyList<CustomizationCount> customizations) =>
        customizations.Count == 0 ? TextSummary.Empty : string.Join(", ", customizations.Select(c => CustomizationNames.CountedOf(view.Worn.Hero, c)));

    private static void WriteTable(StringBuilder text, IReadOnlyList<Column> columns, IEnumerable<IReadOnlyList<string>> rows)
    {
        List<IReadOnlyList<string>> cells = [[.. columns.Select(c => c.Title)], .. rows];
        int[] widths = [.. columns.Select((_, i) => cells.Max(row => row[i].Length))];
        foreach (var row in cells)
        {
            text.AppendLine(string.Join("  ", row.Select((cell, i) => columns[i].Number ? cell.PadLeft(widths[i]) : cell.PadRight(widths[i]))).TrimEnd());
        }
    }
}
