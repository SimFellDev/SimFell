#:project ../src/FellowshipSim.Logs/FellowshipSim.Logs.csproj
#:package Microsoft.Extensions.Configuration.EnvironmentVariables
#:package Microsoft.Extensions.Configuration.UserSecrets
#:property PublishAot=false
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using FellowshipSim.Logs;
using Microsoft.Extensions.Configuration;

const string HeroOption = "--hero";
const string CountOption = "--count";
const string MaxPerPlayerOption = "--max-per-player";
const string PagesOption = "--pages";
const string PartyOption = "--party";
const string DungeonOption = "--dungeon";
const int DefaultCount = 12;
const int DefaultMaxPerPlayer = 2;
const int DefaultMaxPages = 10;
const int RequestTimeoutMinutes = 5;
const int SecondsPerMinute = 60;
const int ResetMarginSeconds = 5;
const string RateLimitQuery = "{ rateLimitData { limitPerHour pointsSpentThisHour pointsResetIn } }";
const string TooManyRequestsText = "returned 429";
const string ServerErrorPattern = @"returned 5\d\d";
const string ClientIdVariable = "FELLOWSHIPLOGS_CLIENT_ID";
const string ClientSecretVariable = "FELLOWSHIPLOGS_CLIENT_SECRET";
const string DataFolder = "data";

var root = Path.GetDirectoryName((string)AppContext.GetData("EntryPointFileDirectoryPath")!)!;
string? hero = null;
string? dungeon = null;
var party = false;
var count = DefaultCount;
var maxPerPlayer = DefaultMaxPerPlayer;
var maxPages = DefaultMaxPages;
for (var i = 0; i < args.Length; i++)
{
    string Next() => i + 1 < args.Length ? args[++i] : throw new ArgumentException($"{args[i]} needs a value.");
    switch (args[i])
    {
        case HeroOption: hero = Next(); break;
        case CountOption: count = int.Parse(Next()); break;
        case MaxPerPlayerOption: maxPerPlayer = int.Parse(Next()); break;
        case PagesOption: maxPages = int.Parse(Next()); break;
        case PartyOption: party = true; break;
        case DungeonOption: dungeon = Next(); break;
        default: Console.Error.WriteLine($"Unknown option {args[i]}."); return 1;
    }
}
if (hero == null)
{
    Console.Error.WriteLine("Usage: dotnet run tools/fetch-fights.cs -- --hero <Hero> [--count 12] [--max-per-player 2] [--pages 10] [--party] [--dungeon <name>]");
    return 1;
}

var credentials = Credentials();
if (credentials == null)
{
    Console.Error.WriteLine("No FellowshipLogs credentials: set FELLOWSHIPLOGS_CLIENT_ID and FELLOWSHIPLOGS_CLIENT_SECRET " +
                            "in the environment or with dotnet user-secrets set <key> <value> --id simfell.");
    return 1;
}

using var http = new HttpClient { Timeout = TimeSpan.FromMinutes(RequestTimeoutMinutes) };
var client = new FellowshipLogsClient(http, credentials.Value.Id, credentials.Value.Secret);
var library = new ReplayLibrary(Path.Combine(root, DataFolder));
Directory.CreateDirectory(library.FightsDirectory);
var patch = GamePatch.Current;
var releasedMs = new DateTimeOffset(patch.Released.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero).ToUnixTimeMilliseconds();

var world = await client.QueryAsync("""
    { worldData { zones { id name encounters { id name } } }
      gameData { classes { slug specs { name slug } } } }
    """);
var zone = world[LogsFields.WorldData]![LogsFields.Zones]!.AsArray().MaxBy(z => (int)z![LogsFields.Id]!)!;
var encounters = zone[LogsFields.Encounters]!.AsArray().Select(e => new RankedEncounter((int)e![LogsFields.Id]!, (string)e[LogsFields.Name]!))
    .Where(e => dungeon == null || e.Name.Equals(dungeon, StringComparison.OrdinalIgnoreCase)).ToList();
if (encounters.Count == 0)
{
    Console.Error.WriteLine($"The zone has no encounter named {dungeon}.");
    return 1;
}
var spec = world[LogsFields.GameData]![LogsFields.Classes]!.AsArray()
    .SelectMany(c => c![LogsFields.Specs]!.AsArray().Select(s => new ClassSpec((string)c[LogsFields.Slug]!, (string)s![LogsFields.Name]!, (string)s[LogsFields.Slug]!)))
    .FirstOrDefault(s => s.Name.Equals(hero, StringComparison.OrdinalIgnoreCase));
if (spec.Name == null)
{
    Console.Error.WriteLine($"FellowshipLogs has no hero named {hero}.");
    return 1;
}
Console.WriteLine($"Zone {(int)zone[LogsFields.Id]!} \"{(string)zone[LogsFields.Name]!}\", {encounters.Count} encounters; {spec.Name} runs of patch {patch.Name} " +
                  $"(from {patch.Released:yyyy-MM-dd}, log format {patch.LogVersion}).");

var taken = new List<TakenFight>();
var skipped = new Dictionary<string, int>();
var queues = encounters.Select(e => new RankingQueue(e.Id, e.Name)).ToList();
var reports = new Dictionary<string, ReportSummary>();
while (taken.Count < count && queues.Any(q => !q.Exhausted))
{
    foreach (var queue in queues.Where(q => !q.Exhausted))
    {
        if (taken.Count >= count) break;
        while (await queue.NextAsync(client, spec.Class, spec.Slug, maxPages) is { } run)
        {
            var reason = await Reject(run);
            if (reason == null) break;
            skipped[reason] = skipped.GetValueOrDefault(reason) + 1;
        }
    }
}

Console.WriteLine($"{taken.Count} of {count} fights wanted.");
foreach (var group in taken.GroupBy(t => t.Encounter)) Console.WriteLine($"  {group.Key}: {group.Count()}");
foreach (var (reason, skippedCount) in skipped.OrderByDescending(s => s.Value)) Console.WriteLine($"  skipped, {reason}: {skippedCount}");
if (taken.Count < count)
{
    Console.WriteLine($"The ranking lists hold {taken.Count} usable runs of patch {patch.Name} within {maxPages} pages per encounter. " +
                      "A larger --pages reads further down the lists.");
}
return 0;

async Task<string?> Reject(JsonNode run)
{
    var code = (string?)run[LogsFields.Report]?[LogsFields.Code];
    var fightId = (int?)run[LogsFields.Report]?[LogsFields.FightId];
    var player = ((string?)run[LogsFields.Name] ?? "").Trim();
    if (code == null || fightId == null) return "no report";
    if ((long?)run[LogsFields.StartTime] is not { } startMs || startMs < releasedMs) return "before the patch";
    if (taken.Any(t => t.Code == code && t.FightId == fightId)) return "fight already taken";
    if (taken.Count(t => t.Player.Equals(player, StringComparison.OrdinalIgnoreCase)) >= maxPerPlayer) return "player cap";

    if (!reports.TryGetValue(code, out var report))
    {
        try { report = reports[code] = await client.GetSummaryAsync(code); }
        catch (FellowshipLogsException exception) when (!Throttled(exception)) { return "report unavailable"; }
    }
    if (!patch.Covers(DateTimeOffset.FromUnixTimeMilliseconds(report.StartTime).UtcDateTime, report.LogVersion)) return "older log format";
    var fight = report.Fights.FirstOrDefault(f => f.Id == fightId);
    var heroes = fight?.Players.Where(p => p.Hero.Equals(spec.Name, StringComparison.OrdinalIgnoreCase)).ToList() ?? [];
    if (heroes.Count == 0) return "hero not in the fight";
    var logged = heroes.FirstOrDefault(p => p.Name.Trim().Equals(player, StringComparison.OrdinalIgnoreCase)) ?? heroes[0];

    await WaitForPointsAsync();
    try
    {
        if (party) await library.GetPartyFightFileAsync(client, code, fightId.Value);
        else await library.GetRawFightFileAsync(client, code, fightId.Value, logged.Id);
    }
    catch (FellowshipLogsException exception) when (!Throttled(exception)) { return "download failed"; }
    var encounter = queues.First(q => q.Holds(run)).Name;
    taken.Add(new TakenFight(encounter, player, code, fightId.Value));
    Console.WriteLine($"  {encounter}: {player} {code} fight {fightId} ({fight!.Name}, {fight.DurationSeconds / SecondsPerMinute:F0} min)");
    return null;
}

async Task WaitForPointsAsync()
{
    const int Reserve = 600;
    var rate = (await client.QueryAsync(RateLimitQuery))[LogsFields.RateLimitData]!;
    var left = (double)rate[LogsFields.LimitPerHour]! - (double)rate[LogsFields.PointsSpentThisHour]!;
    if (left >= Reserve) return;
    var wait = (int)rate[LogsFields.PointsResetIn]! + ResetMarginSeconds;
    Console.WriteLine($"  {left:F0} FellowshipLogs points left this hour; waiting {wait}s for the reset.");
    await Task.Delay(TimeSpan.FromSeconds(wait));
}

static bool Throttled(FellowshipLogsException exception) =>
    exception.Message.Contains(TooManyRequestsText) || System.Text.RegularExpressions.Regex.IsMatch(exception.Message, ServerErrorPattern);

static FellowshipLogsCredentials? Credentials()
{
    var configuration = new ConfigurationBuilder()
        .AddUserSecrets(Assembly.GetEntryAssembly()!)
        .AddEnvironmentVariables()
        .Build();
    var id = configuration[ClientIdVariable];
    var secret = configuration[ClientSecretVariable];
    return !string.IsNullOrWhiteSpace(id) && !string.IsNullOrWhiteSpace(secret) ? new FellowshipLogsCredentials(id, secret) : null;
}

sealed class RankingQueue(int encounterId, string name)
{
    private readonly Queue<JsonNode> _runs = new();
    private readonly HashSet<JsonNode> _read = [];
    private int _page;
    private bool _lastPage;

    public string Name { get; } = name;
    public bool Exhausted => _lastPage && _runs.Count == 0;

    public bool Holds(JsonNode run) => _read.Contains(run);

    public async Task<JsonNode?> NextAsync(FellowshipLogsClient client, string classSlug, string specSlug, int maxPages)
    {
        if (_runs.Count == 0 && !_lastPage)
        {
            _page++;
            var data = await client.QueryAsync(
                $"{{ worldData {{ encounter(id: {encounterId}) {{ characterRankings(className: \"{classSlug}\", specName: \"{specSlug}\", page: {_page}) }} }} }}");
            var page = data[LogsFields.WorldData]![LogsFields.Encounter]![LogsFields.CharacterRankings]!;
            foreach (var run in page[LogsFields.Rankings]?.AsArray() ?? [])
            {
                if (run == null) continue;
                _runs.Enqueue(run);
                _read.Add(run);
            }
            _lastPage = (bool?)page[LogsFields.HasMorePages] != true || _page >= maxPages;
        }
        return _runs.TryDequeue(out var next) ? next : null;
    }
}

readonly record struct TakenFight(string Encounter, string Player, string Code, int FightId);

readonly record struct RankedEncounter(int Id, string Name);

readonly record struct ClassSpec(string Class, string Name, string Slug);

readonly record struct FellowshipLogsCredentials(string Id, string Secret);

static class LogsFields
{
    public const string WorldData = "worldData";
    public const string Zones = "zones";
    public const string Id = "id";
    public const string Name = "name";
    public const string Encounters = "encounters";
    public const string Encounter = "encounter";
    public const string GameData = "gameData";
    public const string Classes = "classes";
    public const string Specs = "specs";
    public const string Slug = "slug";
    public const string Report = "report";
    public const string Code = "code";
    public const string FightId = "fightID";
    public const string StartTime = "startTime";
    public const string CharacterRankings = "characterRankings";
    public const string Rankings = "rankings";
    public const string HasMorePages = "hasMorePages";
    public const string RateLimitData = "rateLimitData";
    public const string LimitPerHour = "limitPerHour";
    public const string PointsSpentThisHour = "pointsSpentThisHour";
    public const string PointsResetIn = "pointsResetIn";
}
