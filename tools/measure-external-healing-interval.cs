// Measures ExternalHealing.DefaultInterval from the tank slices in data/fights: the median seconds from a hit on the tank
// with a health loss above 0 to the next heal on it from another player with `amount` above 0, over every such hit of the
// slices. A hit is a `damage` event on the tank from a source that is no player of the fight; its health loss is
// max(`amount` - `absorbed`, 0), since the logged `amount` has the shield-absorbed part in it (WP20: damage driver
// 0x1450DCF40, health falls by max(round(T x DamageMitigationScale) - A, 0) at 0x1450DD3E9). A heal is a `heal` event on
// the tank whose source is another player of the fight. A hit with no heal after it is left out. --by-amount takes a hit
// with `amount` above 0 in place of a health loss above 0.
//
//     dotnet run tools/measure-external-healing-interval.cs -- [--per-hero 2] [<slice.raw.json> ...]
//
// With no slice named, the slices are the first --per-hero (file name order) of each hero with role Tank: player slices
// (<report>_fight<N>_p<player>.raw.json) of the patch the engine models (GamePatch.Current), the slice's player being of that
// hero. The script prints each slice's hits and median, each other tank slice's median beside them, and the median over
// the slices.
#:project ../src/FellowshipSim.Core/FellowshipSim.Core.csproj
#:project ../src/FellowshipSim.Logs/FellowshipSim.Logs.csproj
#:property PublishAot=false
using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Import;
using FellowshipSim.Logs;

string fights = Path.Combine((string)AppContext.GetData("EntryPointFileDirectoryPath")!, "..", "data", "fights");
int perHero = 2;
var named = new List<string>();
for (int i = 0; i < args.Length; i++)
{
    if (args[i] == "--per-hero") perHero = int.Parse(args[++i], CultureInfo.InvariantCulture);
    else if (args[i] == "--by-amount") ByAmount = true;
    else named.Add(args[i]);
}

var slicePattern = new Regex(@"^(?<report>[A-Za-z0-9]+)_fight(?<fight>\d+)_p(?<player>\d+)\.raw\.json$");
var tankSlices = new List<(string Path, string Hero)>();
foreach (string path in named.Count > 0 ? [] : Directory.GetFiles(fights, "*_p*.raw.json").Order(StringComparer.Ordinal).ToArray())
{
    var match = slicePattern.Match(Path.GetFileName(path));
    if (!match.Success) continue;
    var head = Head(path);
    int player = int.Parse(match.Groups["player"].Value, CultureInfo.InvariantCulture);
    if (!head.Heroes.TryGetValue(player, out var hero) || GameHeroData.ByName(hero)?.Role != Role.Tank) continue;
    var start = DateTimeOffset.FromUnixTimeMilliseconds(head.ReportStart).UtcDateTime;
    if (!GamePatch.Current.Covers(start, null)) continue;
    tankSlices.Add((path, hero));
}

var chosen = named.Count > 0
    ? named.Select(p => (Path: Path.GetFullPath(p), Hero: "")).ToList()
    : tankSlices.GroupBy(s => s.Hero).OrderBy(g => g.Key, StringComparer.Ordinal).SelectMany(g => g.Take(perHero)).ToList();

var pooled = new List<double>();
Console.WriteLine("Slices measured:");
foreach (var (path, hero) in chosen)
{
    var gaps = Gaps(path);
    pooled.AddRange(gaps);
    Console.WriteLine($"  {Path.GetFileName(path),-42} {hero,-8} hits {gaps.Count,5}  median {Median(gaps):0.000} s");
}
Console.WriteLine($"Median over the {chosen.Count} slices: {Median(pooled):0.000} s ({pooled.Count} hits)");

if (named.Count == 0)
{
    Console.WriteLine();
    Console.WriteLine("Every tank slice of the patch:");
    var all = new List<double>();
    foreach (var (path, hero) in tankSlices)
    {
        var gaps = Gaps(path);
        all.AddRange(gaps);
        Console.WriteLine($"  {Path.GetFileName(path),-42} {hero,-8} hits {gaps.Count,5}  median {Median(gaps):0.000} s");
    }
    Console.WriteLine($"Median over the {tankSlices.Count} tank slices: {Median(all):0.000} s ({all.Count} hits)");
}

static double Median(List<double> values)
{
    if (values.Count == 0) return double.NaN;
    var sorted = values.Order().ToList();
    int mid = sorted.Count / 2;
    return sorted.Count % 2 == 1 ? sorted[mid] : (sorted[mid - 1] + sorted[mid]) / 2;
}

// The seconds from each hit on the slice's tank to the next heal on it from another player, in event order.
static List<double> Gaps(string path)
{
    var match = Regex.Match(Path.GetFileName(path), @"_p(\d+)\.raw\.json$");
    int tank = int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture);
    var head = Head(path);
    var gaps = new List<double>();
    var waiting = new List<double>();
    foreach (var e in Events(path))
    {
        string? type = e.TryGetProperty("type", out var t) && t.ValueKind == JsonValueKind.String ? t.GetString() : null;
        if (type is not ("damage" or "heal")) continue;
        if (Id(e, "targetID") != tank || Number(e, "amount") <= 0) continue;
        int? source = Id(e, "sourceID");
        double time = Number(e, "timestamp");
        bool fromPlayer = source is { } s && head.Players.Contains(s);
        bool healthLoss = ByAmount || Number(e, "amount") - Number(e, "absorbed") > 0;
        if (type == "damage" && !fromPlayer && healthLoss) waiting.Add(time);
        else if (type == "heal" && fromPlayer && source != tank)
        {
            foreach (double hit in waiting) gaps.Add((time - hit) / 1000.0);
            waiting.Clear();
        }
    }
    return gaps;
}

static int? Id(JsonElement e, string name) =>
    e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number ? (int)v.GetDouble() : null;

static double Number(JsonElement e, string name) =>
    e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetDouble() : 0;

// The file's events, each an object of its "events" array, in order.
static IEnumerable<JsonElement> Events(string path)
{
    var bytes = File.ReadAllBytes(path);
    var list = new List<JsonElement>();
    var reader = new Utf8JsonReader(bytes);
    reader.Read();
    while (reader.Read() && reader.TokenType == JsonTokenType.PropertyName)
    {
        bool events = reader.ValueTextEquals("events"u8);
        reader.Read();
        if (!events)
        {
            reader.Skip();
            continue;
        }
        while (reader.Read() && reader.TokenType == JsonTokenType.StartObject)
        {
            using var document = JsonDocument.ParseValue(ref reader);
            list.Add(document.RootElement.Clone());
        }
        break;
    }
    return list;
}

// The file's report start, the fight's players with each one's hero, and its dungeonstart level, read up to its events.
static (long ReportStart, HashSet<int> Players, Dictionary<int, string> Heroes, int? Level) Head(string path)
{
    using var stream = File.OpenRead(path);
    var buffer = new byte[Math.Min(stream.Length, 4 << 20)];
    int read = stream.ReadAtLeast(buffer, buffer.Length, throwOnEndOfStream: false);
    var reader = new Utf8JsonReader(buffer.AsSpan(0, read), isFinalBlock: false, default);
    long start = 0;
    var players = new HashSet<int>();
    var heroes = new Dictionary<int, string>();
    int? level = null;
    reader.Read();
    while (reader.Read() && reader.TokenType == JsonTokenType.PropertyName)
    {
        string name = reader.GetString()!;
        reader.Read();
        if (name == "events")
        {
            // The dungeonstart event comes first among the events.
            while (reader.Read() && reader.TokenType == JsonTokenType.StartObject)
            {
                if (!JsonDocument.TryParseValue(ref reader, out var document)) break;
                using (document)
                {
                    var e = document.RootElement;
                    if (e.TryGetProperty("type", out var t) && t.GetString() == "dungeonstart")
                    {
                        level = (int)Number(e, "level");
                        break;
                    }
                }
            }
            break;
        }
        if (!JsonDocument.TryParseValue(ref reader, out var value)) break;
        using (value)
        {
            var v = value.RootElement;
            if (name == "report_start_time") start = (long)v.GetDouble();
            else if (name == "fight") players = v.GetProperty("friendlyPlayers").EnumerateArray().Select(p => (int)p.GetDouble()).ToHashSet();
            else if (name == "master_data")
            {
                foreach (var actor in v.GetProperty("actors").EnumerateArray())
                {
                    if (actor.GetProperty("type").GetString() == "Player") heroes[(int)actor.GetProperty("id").GetDouble()] = actor.GetProperty("subType").GetString()!;
                }
            }
        }
    }
    return (start, players, heroes, level);
}

/// <summary>True with --by-amount: a hit counts by its logged `amount` in place of its health loss.</summary>
partial class Program
{
    static bool ByAmount;
}
