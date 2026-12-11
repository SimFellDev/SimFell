using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using FellowshipSim.Core.Dungeons;
using FellowshipSim.Engine.Replay;

namespace FellowshipSim.Tests;

internal static partial class WholeFightFiles
{
    private static string FightsDirectory => Path.Combine(TestPaths.RepositoryRoot, "data", "fights");

    public static IReadOnlyList<string> All() =>
        Directory.Exists(FightsDirectory)
            ? Directory.GetFiles(FightsDirectory, "*.raw.json").Where(f => !PlayerSlice().IsMatch(Path.GetFileName(f))).Order().ToList()
            : [];

    public static IReadOnlyList<string> SlicesOf(string wholeFightPath)
    {
        string stem = Path.GetFileName(wholeFightPath)[..^".raw.json".Length];
        return Directory.GetFiles(FightsDirectory, $"{stem}_p*.raw.json").Order().ToList();
    }

    public static DifficultyLevel? DifficultyOf(JsonDocument dungeonFight)
    {
        var fight = dungeonFight.RootElement.GetProperty("fight");
        return LoggedDifficulty.Of(fight.GetProperty("difficultyLevel").GetInt32(), fight.TryGetProperty("gameMode", out var mode) ? mode.GetInt32() : null);
    }

    public static JsonDocument AsEternal(JsonDocument dungeonFight)
    {
        var node = JsonNode.Parse(dungeonFight.RootElement.GetRawText())!;
        if ((int?)node["fight"]!["gameMode"] == LoggedDifficulty.OtherGameMode) node["fight"]!["gameMode"] = LoggedDifficulty.EternalGameMode;
        return JsonDocument.Parse(node.ToJsonString());
    }

    [GeneratedRegex(@"_p\d+\.raw\.json$")]
    private static partial Regex PlayerSlice();
}
