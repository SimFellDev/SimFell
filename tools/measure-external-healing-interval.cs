#:project ../src/FellowshipSim.Core/FellowshipSim.Core.csproj
#:project ../src/FellowshipSim.Logs/FellowshipSim.Logs.csproj
#:property PublishAot=false
using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Import;
using FellowshipSim.Logs;

const string ParentFolder = "..";
const string DataFolder = "data";
const string FightsFolder = "fights";
const string SliceFilePattern = "*_p*.raw.json";
var fights = Path.Combine((string)AppContext.GetData("EntryPointFileDirectoryPath")!, ParentFolder, DataFolder, FightsFolder);
var perHero = DefaultSlicesPerHero;
var named = new List<string>();
for (var i = 0; i < args.Length; i++)
{
    if (args[i] == PerHeroOption) perHero = int.Parse(args[++i], CultureInfo.InvariantCulture);
    else if (args[i] == ByAmountOption) ByAmount = true;
    else named.Add(args[i]);
}

var slicePattern = new Regex(@"^(?<report>[A-Za-z0-9]+)_fight(?<fight>\d+)_p(?<player>\d+)\.raw\.json$");
var tankSlices = new List<TankSlice>();
foreach (var path in named.Count > 0 ? [] : Directory.GetFiles(fights, SliceFilePattern).Order(StringComparer.Ordinal).ToArray())
{
    var match = slicePattern.Match(Path.GetFileName(path));
    if (!match.Success) continue;
    var head = Head(path);
    var player = int.Parse(match.Groups[PlayerGroup].Value, CultureInfo.InvariantCulture);
    if (!head.Heroes.TryGetValue(player, out var hero) || GameHeroData.ByName(hero)?.Role != Role.Tank) continue;
    var start = DateTimeOffset.FromUnixTimeMilliseconds(head.ReportStart).UtcDateTime;
    if (!GamePatch.Current.Covers(start, null)) continue;
    tankSlices.Add(new TankSlice(path, hero));
}

var chosen = named.Count > 0
    ? named.Select(p => new TankSlice(Path.GetFullPath(p), "")).ToList()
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
    var mid = sorted.Count / 2;
    return int.IsOddInteger(sorted.Count) ? sorted[mid] : (sorted[mid - 1] + sorted[mid]) / 2;
}

static List<double> Gaps(string path)
{
    var match = Regex.Match(Path.GetFileName(path), @"_p(\d+)\.raw\.json$");
    var tank = int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture);
    var head = Head(path);
    var gaps = new List<double>();
    var waiting = new List<double>();
    foreach (var logEvent in Events(path))
    {
        var type = logEvent.TryGetProperty(TypeProperty, out var typeElement) && typeElement.ValueKind == JsonValueKind.String ? typeElement.GetString() : null;
        if (type is not (DamageType or HealType)) continue;
        if (Id(logEvent, TargetIdProperty) != tank || Number(logEvent, AmountProperty) <= 0) continue;
        var source = Id(logEvent, SourceIdProperty);
        var time = Number(logEvent, TimestampProperty);
        var fromPlayer = source is { } sourceId && head.Players.Contains(sourceId);
        var healthLoss = ByAmount || Number(logEvent, AmountProperty) - Number(logEvent, AbsorbedProperty) > 0;
        if (type == DamageType && !fromPlayer && healthLoss) waiting.Add(time);
        else if (type == HealType && fromPlayer && source != tank)
        {
            foreach (var hit in waiting) gaps.Add((time - hit) / SimTime.MillisecondsPerSecond);
            waiting.Clear();
        }
    }
    return gaps;
}

static int? Id(JsonElement logEvent, string name) =>
    logEvent.TryGetProperty(name, out var property) && property.ValueKind == JsonValueKind.Number ? (int)property.GetDouble() : null;

static double Number(JsonElement logEvent, string name) =>
    logEvent.TryGetProperty(name, out var property) && property.ValueKind == JsonValueKind.Number ? property.GetDouble() : 0;

static IEnumerable<JsonElement> Events(string path)
{
    var bytes = File.ReadAllBytes(path);
    var list = new List<JsonElement>();
    var reader = new Utf8JsonReader(bytes);
    reader.Read();
    while (reader.Read() && reader.TokenType == JsonTokenType.PropertyName)
    {
        var events = reader.ValueTextEquals(EventsProperty);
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

static FightHead Head(string path)
{
    using var stream = File.OpenRead(path);
    var buffer = new byte[Math.Min(stream.Length, HeadBytes)];
    var read = stream.ReadAtLeast(buffer, buffer.Length, throwOnEndOfStream: false);
    var reader = new Utf8JsonReader(buffer.AsSpan(0, read), isFinalBlock: false, default);
    var start = 0L;
    var players = new HashSet<int>();
    var heroes = new Dictionary<int, string>();
    int? level = null;
    reader.Read();
    while (reader.Read() && reader.TokenType == JsonTokenType.PropertyName)
    {
        var name = reader.GetString()!;
        reader.Read();
        if (name == EventsProperty)
        {
            while (reader.Read() && reader.TokenType == JsonTokenType.StartObject)
            {
                if (!JsonDocument.TryParseValue(ref reader, out var document)) break;
                using (document)
                {
                    var logEvent = document.RootElement;
                    if (logEvent.TryGetProperty(TypeProperty, out var typeElement) && typeElement.GetString() == DungeonStartType)
                    {
                        level = (int)Number(logEvent, LevelProperty);
                        break;
                    }
                }
            }
            break;
        }
        if (!JsonDocument.TryParseValue(ref reader, out var value)) break;
        using (value)
        {
            var root = value.RootElement;
            if (name == ReportStartTimeProperty) start = (long)root.GetDouble();
            else if (name == FightProperty) players = root.GetProperty(FriendlyPlayersProperty).EnumerateArray().Select(p => (int)p.GetDouble()).ToHashSet();
            else if (name == MasterDataProperty)
            {
                foreach (var actor in root.GetProperty(ActorsProperty).EnumerateArray())
                {
                    if (actor.GetProperty(TypeProperty).GetString() == PlayerActorType) heroes[(int)actor.GetProperty(IdProperty).GetDouble()] = actor.GetProperty(SubTypeProperty).GetString()!;
                }
            }
        }
    }
    return new FightHead(start, players, heroes, level);
}

partial class Program
{
    const int DefaultSlicesPerHero = 2;
    const string PerHeroOption = "--per-hero";
    const string ByAmountOption = "--by-amount";
    const string PlayerGroup = "player";
    const string TypeProperty = "type";
    const string DamageType = "damage";
    const string HealType = "heal";
    const string DungeonStartType = "dungeonstart";
    const string TargetIdProperty = "targetID";
    const string SourceIdProperty = "sourceID";
    const string AmountProperty = "amount";
    const string AbsorbedProperty = "absorbed";
    const string TimestampProperty = "timestamp";
    const string LevelProperty = "level";
    const string EventsProperty = "events";
    const int HeadBytes = 4 << 20;
    const string ReportStartTimeProperty = "report_start_time";
    const string FightProperty = "fight";
    const string FriendlyPlayersProperty = "friendlyPlayers";
    const string MasterDataProperty = "master_data";
    const string ActorsProperty = "actors";
    const string IdProperty = "id";
    const string SubTypeProperty = "subType";
    const string PlayerActorType = "Player";

    static bool ByAmount;

    readonly record struct TankSlice(string Path, string Hero);

    readonly record struct FightHead(long ReportStart, HashSet<int> Players, Dictionary<int, string> Heroes, int? Level);
}
