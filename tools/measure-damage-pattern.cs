#:project ../src/FellowshipSim.Engine/FellowshipSim.Engine.csproj
#:property PublishAot=false
using System.Globalization;
using System.Text.RegularExpressions;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Engine;
using FellowshipSim.Engine;
using FellowshipSim.Engine.Replay;
using FellowshipSim.Logs;

CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;
CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
var root = Path.GetDirectoryName((string)AppContext.GetData("EntryPointFileDirectoryPath")!)!;
const string DataFolder = "data";
const string FightsFolder = "fights";
var folder = args.Length > 0 ? args[0] : Path.Combine(root, DataFolder, FightsFolder);
const string ReportStartTimeProperty = "report_start_time";
const string FightProperty = "fight";
const string GameZoneProperty = "gameZone";
const string NameProperty = "name";
var wholeFight = new Regex(@"^[A-Za-z0-9]+_fight\d+\.raw\.json$");

var readings = new List<PatternReading>();
var refused = new List<string>();
var dungeons = new SortedDictionary<string, int>(StringComparer.Ordinal);
var perFile = new List<string>();
foreach (var path in Directory.GetFiles(folder).Where(p => wholeFight.IsMatch(Path.GetFileName(p))).Order(StringComparer.Ordinal))
{
    var name = Path.GetFileName(path).Replace(".raw.json", "");
    var bytes = File.ReadAllBytes(path);
    try
    {
        using var summary = WholeFight.ToDungeonFight(bytes);
        var summaryRoot = summary.RootElement;
        var start = DateTimeOffset.FromUnixTimeMilliseconds((long)summaryRoot.GetProperty(ReportStartTimeProperty).GetDouble()).UtcDateTime;
        if (!GamePatch.Current.Covers(start, null))
        {
            refused.Add($"{name}: {start:yyyy-MM-dd}, before {GamePatch.Current.Name}");
            continue;
        }
        var reading = PatternReader.Read(bytes, fight: name);
        readings.Add(reading);
        var dungeon = summaryRoot.GetProperty(FightProperty).GetProperty(GameZoneProperty).GetProperty(NameProperty).GetString() ?? "";
        dungeons[dungeon] = dungeons.GetValueOrDefault(dungeon) + 1;
        var log = reading.Groups.Sum(g => g.BaseAmount) / reading.Seconds(IncomingHitPhase.Any);
        var sim = reading.Kinds().Sum(k => reading.PatternRate(k) * reading.Seconds(k.Phase)) / reading.Seconds(IncomingHitPhase.Any);
        perFile.Add($"  {name} ({dungeon}): boss {reading.BossSeconds:F0} s, trash {reading.TrashSeconds:F0} s, log {log:F1} base a second, pattern {sim:F1} ({sim / log:F4})");
    }
    catch (ArgumentException exception)
    {
        refused.Add($"{name}: {exception.Message}");
    }
}

var all = PatternReading.Combine(readings);
Console.WriteLine($"Files read: {readings.Count}; refused: {refused.Count}");
foreach (var reason in refused) Console.WriteLine($"  {reason}");
Console.WriteLine($"Dungeons: {dungeons.Count}: {string.Join(", ", dungeons.Select(d => $"{d.Key} {d.Value}"))}");
Console.WriteLine($"Boss seconds {all.BossSeconds:F0}, trash seconds {all.TrashSeconds:F0}; members {all.Members(IncomingHitPhase.Boss):F3} (boss), {all.Members(IncomingHitPhase.Trash):F3} (trash)");
Console.WriteLine();
Console.WriteLine("Groups:");
foreach (var group in all.Groups)
{
    Console.WriteLine($"{group.Phase} {group.Name} target={group.Target} count={group.Count}: {group.Hits} hits, {group.Casts} casts, {group.Fights.Count} fights; median base {PatternGroup.Median(group.Amounts):F1} of {group.Amounts.Count} landed; " +
        $"{all.BaseRate(group):F2} base a second ({group.BaseAmount / (all.Seconds(IncomingHitPhase.Boss) + all.Seconds(IncomingHitPhase.Trash)) * Percentage.PerFraction / all.Groups.Sum(x => x.BaseAmount / (all.Seconds(IncomingHitPhase.Boss) + all.Seconds(IncomingHitPhase.Trash))):F2}% of all)");
    Console.WriteLine($"    presets {string.Join(", ", group.Presets.OrderByDescending(p => p.Value).Select(p => $"{p.Key} {p.Value}"))}; schools {string.Join(", ", group.Schools.Select(s => $"{s.Key} {s.Value}"))}");
    if (group.Bursts.Count > 0) Console.WriteLine($"    bursts: {group.Bursts.Count}, median {PatternGroup.Median(group.Bursts.Select(b => (double)b).ToList()):F1}, sizes {string.Join(" ", group.Bursts.GroupBy(b => b).OrderBy(b => b.Key).Select(b => $"{b.Key}:{b.Count()}"))}; median gap {PatternGroup.Median(group.BurstGaps):F2} s");
    if (group.Periods.Count > 0) Console.WriteLine($"    dot: {group.Periods.Count} applications, median period {PatternGroup.Median(group.Periods):F2} s, median duration {PatternGroup.Median(group.Durations):F2} s");
    Console.WriteLine($"    fights: {string.Join(", ", group.Fights.Order(StringComparer.Ordinal))}");
}
Console.WriteLine();
Console.WriteLine("Lines (every file together):");
foreach (var kind in all.Kinds()) Console.WriteLine(IncomingHitLine.Format(kind));
Console.WriteLine();
Console.WriteLine("Each line's groups (the line's own first, then those folded into it):");
var hosts = all.Hosts();
foreach (var line in hosts.GroupBy(h => h.Value, h => h.Key))
{
    var groups = line.OrderByDescending(g => g == line.Key).ToList();
    Console.WriteLine($"{line.Key.Phase} {line.Key.Name} {line.Key.Target} {line.Key.Count}: {groups.Sum(g => g.Hits)} hits, {groups.Sum(g => g.Casts)} casts, " +
        $"{groups.SelectMany(g => g.Fights).Distinct().Count()} fights; folded: {string.Join(", ", groups.Skip(1).Select(g => $"{g.Name} {g.Target} {g.Count} ({g.Hits} hits)"))}");
}
Console.WriteLine();
var logAll = all.Groups.Sum(g => g.BaseAmount) / all.Seconds(IncomingHitPhase.Any);
var simAll = all.Kinds().Sum(k => all.PatternRate(k) * all.Seconds(k.Phase)) / all.Seconds(IncomingHitPhase.Any);
Console.WriteLine($"Base amount a second, every file: log {logAll:F2}, pattern {simAll:F2} ({simAll / logAll:F5})");
Console.WriteLine();

var onTank = all.Groups.Where(g => g.Target == IncomingHitTarget.Tank && g.Name is PatternReader.TankBuster or PatternReader.PhysicalHit or PatternReader.Spell)
    .SelectMany(g => g.Amounts).Order().ToList();
var auto = all.Groups.Where(g => g.Name == PatternReader.AutoAttack).SelectMany(g => g.Amounts).Order().ToList();
string Quantiles(List<double> values) => values.Count == 0 ? "none" : string.Join(", ", MeasureEdges.Quantiles.Select(q => $"p{q * Percentage.PerFraction:F0} {values[(int)Math.Min(values.Count - 1, q * values.Count)]:F2}"));
Console.WriteLine($"Auto attack base amounts ({auto.Count}): {Quantiles(auto)}");
Console.WriteLine($"Base amounts of the hits on the tank alone, no auto attack, no damage over time ({onTank.Count}): {Quantiles(onTank)}");
foreach (var edge in MeasureEdges.TankHitAmounts)
    Console.WriteLine($"  at or above {edge}: {onTank.Count(a => a >= edge)} hits ({onTank.Where(a => a >= edge).Sum() / Math.Max(1, onTank.Sum()) * Percentage.PerFraction:F1}% of their base amount)");
var gaps = all.Groups.SelectMany(g => g.BurstGaps).Order().ToList();
Console.WriteLine($"Burst gaps within {PatternReader.BurstGapSeconds} s ({gaps.Count}): {Quantiles(gaps)}");
foreach (var edge in MeasureEdges.BurstGaps) Console.WriteLine($"  up to {edge} s: {gaps.Count(g => g <= edge)}");
Console.WriteLine();
Console.WriteLine("Each file's pattern rate against its log's:");
foreach (var line in perFile) Console.WriteLine(line);
static class MeasureEdges
{
    public static readonly double[] Quantiles = [0.1, 0.25, 0.5, 0.75, 0.9, 0.95, 0.99];
    public static readonly double[] TankHitAmounts = [250.0, 500, 750, 1000, 1500, 2000, 3000, 5000];
    public static readonly double[] BurstGaps = [0.25, 0.5, 1.0, 1.5, 2.0];
}
