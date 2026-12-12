using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using FellowshipSim.Core.Dungeons;
using FellowshipSim.Engine.Replay;

namespace FellowshipSim.Tests;

internal static partial class WholeFightFiles
{
    private readonly record struct ByteRange(int Start, int End);

    private static string FightsDirectory => Path.Combine(TestPaths.RepositoryRoot, "data", "fights");

    public static IReadOnlyList<string> All() =>
        Directory.Exists(FightsDirectory)
            ? Directory.GetFiles(FightsDirectory, "*.raw.json").Where(f => !PlayerSlice().IsMatch(Path.GetFileName(f))).Order().ToList()
            : [];

    public static IReadOnlyList<string> SlicesOf(string wholeFightPath)
    {
        var stem = Path.GetFileName(wholeFightPath)[..^".raw.json".Length];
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

    public static byte[] WithoutCombatantInfo(byte[] raw, string hero)
    {
        var actor = FightParty.Read(raw).Members.Single(m => m.Hero == hero).ActorId;
        var cut = new List<ByteRange>();
        RawEvents.ForEach(raw, RawFightHead.Read(raw).EventsStart, (in RawEvent e) =>
        {
            if (e.Type == RawEventType.CombatantInfo && e.SourceId == actor) cut.Add(new ByteRange(e.Start, Array.IndexOf(raw, (byte)',', e.Start + e.Length) + 1));
        });
        Assert.NotEmpty(cut);
        var kept = new List<byte>(raw.Length);
        var from = 0;
        foreach (var (start, end) in cut)
        {
            kept.AddRange(raw.AsSpan(from, start - from));
            from = end;
        }
        kept.AddRange(raw.AsSpan(from));
        return [.. kept];
    }

    [GeneratedRegex(@"_p\d+\.raw\.json$")]
    private static partial Regex PlayerSlice();
}
