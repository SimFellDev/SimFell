using System.Globalization;
using System.Text;
using Fellowship.SDK;
using Fellowship.SDK.Calculations;
using Fellowship.SDK.Documents;
using Fellowship.SDK.Models;

namespace FellowshipSim.Codex.Generators;

internal static class RunRewardText
{
    private const string Indent = "            ";

    public static string Tables(SettingsFile settings, IReadOnlyList<DungeonDocument> dungeons, List<string> problems)
    {
        var text = new StringBuilder("    public static IReadOnlyDictionary<League, RunRewardTable> Tables { get; } = new Dictionary<League, RunRewardTable>\n    {\n");
        foreach (var entry in settings.RunRewards) text.Append("        [League.").Append(entry.Kind).Append("] = new()\n        {\n").Append(Table(entry, settings, dungeons, problems)).Append("        },\n");
        return text.Append("    };\n").ToString();
    }

    public static string DungeonLevelTypes(SettingsFile settings, IReadOnlyList<DungeonDocument> dungeons)
    {
        var tags = new HashSet<string>(settings.RunRewards.SelectMany(r => r.Leagues).Select(l => l.Tag), StringComparer.Ordinal);
        var text = new StringBuilder("    public static IReadOnlyDictionary<string, LevelType> DungeonLevelTypes { get; } = new Dictionary<string, LevelType>\n    {\n");
        foreach (var dungeon in dungeons.Where(d => (d.LeagueDifficulties ?? []).Any(l => tags.Contains(l.LeagueID))).OrderBy(d => d.Id))
        {
            text.Append("        [").Append(GameTables.Literal((dungeon.Name ?? "").Trim())).Append("] = LevelType.").Append(dungeon.LevelType).Append(",\n");
        }
        return text.Append("    };\n").ToString();
    }

    public static string EternalDifficulties(SettingsFile settings, IReadOnlyList<DungeonDocument> dungeons)
    {
        var tags = new HashSet<string>(settings.RunRewards.Where(r => r.Kind == LeagueKind.Eternal).SelectMany(r => r.Leagues).Select(l => l.Tag), StringComparer.Ordinal);
        var text = new StringBuilder("    public static IReadOnlyDictionary<string, IReadOnlyList<int>> EternalDifficulties { get; } = new Dictionary<string, IReadOnlyList<int>>\n    {\n");
        foreach (var dungeon in dungeons.OrderBy(d => d.Id))
        {
            var difficulties = (dungeon.LeagueDifficulties ?? []).Where(l => tags.Contains(l.LeagueID)).SelectMany(l => l.Difficulties).Distinct().Order().ToList();
            if (difficulties.Count == 0) continue;
            text.Append("        [").Append(GameTables.Literal((dungeon.Name ?? "").Trim())).Append("] = [").Append(string.Join(", ", difficulties)).Append("],\n");
        }
        return text.Append("    };\n").ToString();
    }

    public static string StartItemLevels(IEnumerable<NamedLevel> starts)
    {
        var text = new StringBuilder("    public static IReadOnlyDictionary<GearKind, int> StartItemLevels { get; } = new Dictionary<GearKind, int>\n    {\n");
        foreach (var (kind, level) in starts) text.Append("        [GearKind.").Append(kind).Append("] = ").Append(level).Append(",\n");
        return text.Append("    };\n").ToString();
    }

    private static string Table(RunRewardEntry entry, SettingsFile settings, IReadOnlyList<DungeonDocument> dungeons, List<string> problems)
    {
        var text = new StringBuilder();
        void Property(string name, string? value)
        {
            if (value != null) text.Append(Indent).Append(name).Append(" = ").Append(value).Append(",\n");
        }
        string? CurveOf(Curve? curve, string row)
        {
            if (curve == null) return null;
            if (curve.Interpolation == CurveReading.Linear) return $"new({string.Join(", ", curve.Points.OrderBy(p => p.Time).Select(p => $"new RewardPoint({Number(p.Time)}, {Number(p.Value)})"))})";
            problems.Add($"{row} of {entry.Table} has the interpolation {curve.Interpolation}, and RewardCurve is {CurveReading.Linear}");
            return null;
        }
        string? CurvesOf(RunRewardItemLevels? levels, string row) =>
            CurveOf(levels?.Low, $"{row} Low") is { } low && CurveOf(levels?.High, $"{row} High") is { } high ? $"new({low}, {high})" : null;
        string Dictionary(string types, IEnumerable<string> rows) =>
            $"new Dictionary<{types}>\n{Indent}{{\n{string.Concat(rows.Select(r => $"{Indent}    {r},\n"))}{Indent}}}";

        Property("Leagues", $"[{string.Join(", ", entry.Leagues.Select(l => $"new({GameTables.Literal(l.Name)}, [{string.Join(", ", l.Difficulties)}])"))}]");
        Property("LevelTypes", $"[{string.Join(", ", RunRewardTables.LevelTypes(entry, dungeons).Select(t => $"LevelType.{t}"))}]");
        Property("GearRolls", RollsOf(entry.GearRolls));
        if (entry.GearRollsByLevelType is { Count: > 0 } byLevelType) Property("GearRollsByLevelType", Dictionary("LevelType, GearRolls", byLevelType.Select(r => $"[LevelType.{r.Key}] = {RollsOf(r.Value)}")));
        Property("ExtraGearRolls", CurveOf(entry.ExtraGearRolls, "ExtraGearRolls"));
        Property("ItemLevel", CurvesOf(entry.ItemLevel, "ItemLevel"));
        Property("LegendaryItemLevel", CurveOf(entry.ItemLevel?.Legendary, "ItemLevel Legendary"));
        Property("ItemLevelIncrease", CurvesOf(entry.ItemLevelIncrease, "ItemLevelIncrease"));
        Property("ItemLevelCap", CurveOf(entry.ItemLevelCap, "ItemLevelCap"));
        var weights = (entry.RarityWeights ?? new Dictionary<string, Curve>()).Where(w => w.Value.Points.Any(p => p.Value > 0)).ToList();
        if (weights.Count > 0)
        {
            Property("RarityWeights", Dictionary("GearRarity, RewardCurve", weights.Select(w =>
                $"[GearRarity.{settings.Rarities.First(r => r.Name == w.Key).DisplayName}] = {CurveOf(w.Value, w.Key)}")));
        }
        return text.ToString();
    }

    private static string RollsOf(RunRewardGearRolls rolls) => $"new({rolls.Low}, {rolls.High})";

    private static string Number(double value) => value.ToString("R", CultureInfo.InvariantCulture);
}
