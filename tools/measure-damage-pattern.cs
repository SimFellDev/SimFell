// Measures the built-in default list of the damage pattern (FellowshipSim.Core.Engine.DamagePatternDefaults) with the
// pattern reader (FellowshipSim.Engine.Replay.PatternReader) over the whole-fight files in data/fights
// (<report>_fight<N>.raw.json, every party member's events) of the current patch (GamePatch.Current.Covers of the report's
// start).
//
//     dotnet run tools/measure-damage-pattern.cs [-- <fights folder>]
//
// It prints the files read and refused, the dungeons, the boss and trash seconds, each line's group (hits, casts, fights,
// the median base amount, the logs' base amount a second, presets and schools, bursts, a damage over time's periods and
// durations), the incoming_hit lines of every file together, the distributions behind the tank buster threshold and the
// burst gap, and each file's pattern rate against its log's.
#:project ../src/FellowshipSim.Engine/FellowshipSim.Engine.csproj
#:property PublishAot=false
using System.Globalization;
using System.Text.RegularExpressions;
using FellowshipSim.Core.Engine;
using FellowshipSim.Engine;
using FellowshipSim.Engine.Replay;
using FellowshipSim.Logs;

CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;
CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
string root = Path.GetDirectoryName((string)AppContext.GetData("EntryPointFileDirectoryPath")!)!;
string folder = args.Length > 0 ? args[0] : Path.Combine(root, "data", "fights");
var wholeFight = new Regex(@"^[A-Za-z0-9]+_fight\d+\.raw\.json$");

var readings = new List<PatternReading>();
var refused = new List<string>();
var dungeons = new SortedDictionary<string, int>(StringComparer.Ordinal);
var perFile = new List<string>();
foreach (var path in Directory.GetFiles(folder).Where(p => wholeFight.IsMatch(Path.GetFileName(p))).Order(StringComparer.Ordinal))
{
    string name = Path.GetFileName(path).Replace(".raw.json", "");
    byte[] bytes = File.ReadAllBytes(path);
    try
    {
        using var summary = WholeFight.ToDungeonFight(bytes);
        var root2 = summary.RootElement;
        var start = DateTimeOffset.FromUnixTimeMilliseconds((long)root2.GetProperty("report_start_time").GetDouble()).UtcDateTime;
        if (!GamePatch.Current.Covers(start, null))
        {
            refused.Add($"{name}: {start:yyyy-MM-dd}, before {GamePatch.Current.Name}");
            continue;
        }
        var reading = PatternReader.Read(bytes, fight: name);
        readings.Add(reading);
        string dungeon = root2.GetProperty("fight").GetProperty("gameZone").GetProperty("name").GetString() ?? "";
        dungeons[dungeon] = dungeons.GetValueOrDefault(dungeon) + 1;
        double log = reading.Groups.Sum(g => g.BaseAmount) / reading.Seconds(IncomingHitPhase.Any);
        double sim = reading.Kinds().Sum(k => reading.PatternRate(k) * reading.Seconds(k.Phase)) / reading.Seconds(IncomingHitPhase.Any);
        perFile.Add($"  {name} ({dungeon}): boss {reading.BossSeconds:F0} s, trash {reading.TrashSeconds:F0} s, log {log:F1} base a second, pattern {sim:F1} ({sim / log:F4})");
    }
    catch (ArgumentException e)
    {
        refused.Add($"{name}: {e.Message}");
    }
}

var all = PatternReading.Combine(readings);
Console.WriteLine($"Files read: {readings.Count}; refused: {refused.Count}");
foreach (var r in refused) Console.WriteLine($"  {r}");
Console.WriteLine($"Dungeons: {dungeons.Count}: {string.Join(", ", dungeons.Select(d => $"{d.Key} {d.Value}"))}");
Console.WriteLine($"Boss seconds {all.BossSeconds:F0}, trash seconds {all.TrashSeconds:F0}; members {all.Members(IncomingHitPhase.Boss):F3} (boss), {all.Members(IncomingHitPhase.Trash):F3} (trash)");
Console.WriteLine();
Console.WriteLine("Groups:");
foreach (var g in all.Groups)
{
    Console.WriteLine($"{g.Phase} {g.Name} target={g.Target} count={g.Count}: {g.Hits} hits, {g.Casts} casts, {g.Fights.Count} fights; median base {PatternGroup.Median(g.Amounts):F1} of {g.Amounts.Count} landed; " +
        $"{all.BaseRate(g):F2} base a second ({g.BaseAmount / (all.Seconds(IncomingHitPhase.Boss) + all.Seconds(IncomingHitPhase.Trash)) * 100 / all.Groups.Sum(x => x.BaseAmount / (all.Seconds(IncomingHitPhase.Boss) + all.Seconds(IncomingHitPhase.Trash))):F2}% of all)");
    Console.WriteLine($"    presets {string.Join(", ", g.Presets.OrderByDescending(p => p.Value).Select(p => $"{p.Key} {p.Value}"))}; schools {string.Join(", ", g.Schools.Select(s => $"{s.Key} {s.Value}"))}");
    if (g.Bursts.Count > 0) Console.WriteLine($"    bursts: {g.Bursts.Count}, median {PatternGroup.Median(g.Bursts.Select(b => (double)b).ToList()):F1}, sizes {string.Join(" ", g.Bursts.GroupBy(b => b).OrderBy(b => b.Key).Select(b => $"{b.Key}:{b.Count()}"))}; median gap {PatternGroup.Median(g.BurstGaps):F2} s");
    if (g.Periods.Count > 0) Console.WriteLine($"    dot: {g.Periods.Count} applications, median period {PatternGroup.Median(g.Periods):F2} s, median duration {PatternGroup.Median(g.Durations):F2} s");
    Console.WriteLine($"    fights: {string.Join(", ", g.Fights.Order(StringComparer.Ordinal))}");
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
double logAll = all.Groups.Sum(g => g.BaseAmount) / all.Seconds(IncomingHitPhase.Any);
double simAll = all.Kinds().Sum(k => all.PatternRate(k) * all.Seconds(k.Phase)) / all.Seconds(IncomingHitPhase.Any);
Console.WriteLine($"Base amount a second, every file: log {logAll:F2}, pattern {simAll:F2} ({simAll / logAll:F5})");
Console.WriteLine();

// The tank buster threshold: the base amounts of the casts on the tank alone that are no auto attack and no damage over time.
var onTank = all.Groups.Where(g => g.Target == IncomingHitTarget.Tank && g.Name is PatternReader.TankBuster or PatternReader.PhysicalHit or PatternReader.Spell)
    .SelectMany(g => g.Amounts).Order().ToList();
var auto = all.Groups.Where(g => g.Name == PatternReader.AutoAttack).SelectMany(g => g.Amounts).Order().ToList();
string Quantiles(List<double> v) => v.Count == 0 ? "none" : string.Join(", ", new[] { 0.1, 0.25, 0.5, 0.75, 0.9, 0.95, 0.99 }.Select(q => $"p{q * 100:F0} {v[(int)Math.Min(v.Count - 1, q * v.Count)]:F2}"));
Console.WriteLine($"Auto attack base amounts ({auto.Count}): {Quantiles(auto)}");
Console.WriteLine($"Base amounts of the hits on the tank alone, no auto attack, no damage over time ({onTank.Count}): {Quantiles(onTank)}");
foreach (double edge in new[] { 250.0, 500, 750, 1000, 1500, 2000, 3000, 5000 })
    Console.WriteLine($"  at or above {edge}: {onTank.Count(a => a >= edge)} hits ({onTank.Where(a => a >= edge).Sum() / Math.Max(1, onTank.Sum()) * 100:F1}% of their base amount)");
var gaps = all.Groups.SelectMany(g => g.BurstGaps).Order().ToList();
Console.WriteLine($"Burst gaps within {PatternReader.BurstGapSeconds} s ({gaps.Count}): {Quantiles(gaps)}");
foreach (double edge in new[] { 0.25, 0.5, 1.0, 1.5, 2.0 }) Console.WriteLine($"  up to {edge} s: {gaps.Count(g => g <= edge)}");
Console.WriteLine();
Console.WriteLine("Each file's pattern rate against its log's:");
foreach (var line in perFile) Console.WriteLine(line);
