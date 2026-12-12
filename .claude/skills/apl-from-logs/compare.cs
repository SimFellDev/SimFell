#:project ../../../src/FellowshipSim.Engine/FellowshipSim.Engine.csproj
#:property PublishAot=false
#:property JsonSerializerIsReflectionEnabledByDefault=true
#:property ServerGarbageCollection=true
#:property ConcurrentGarbageCollection=false
using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using FellowshipSim.Core.Engine;
using FellowshipSim.Engine;

const string FightFile = "fight.json";
const string LogFile = "log.json";
const string CharacterFile = "character.simc";
const string DungeonFile = "dungeon.simc";
const string RunsFolder = "runs";
const string HeroProperty = "hero";
const string FightSecondsProperty = "fightSeconds";
const string MeanAliveProperty = "meanAlive";
const string HeroDamageProperty = "heroDamage";
const string DamageProperty = "damage";
const string CastsProperty = "casts";
const string IdProperty = "id";
const string NameProperty = "name";
const string HitsProperty = "hits";
const string CritsProperty = "crits";
const string CountProperty = "count";
const int MinArguments = 2;
const int MaxArguments = 4;
const int IterationsArgument = 2;
const int ThreadsArgument = 3;
const int DefaultIterations = 200;
const int DefaultThreads = 8;

CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;
CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
if (args.Length is < MinArguments or > MaxArguments)
{
    Console.Error.WriteLine("Usage: dotnet run .claude/skills/apl-from-logs/compare.cs -- <out dir> <action list file> [<iterations>=200] [<threads>=8]");
    return 1;
}
var outDir = Path.GetFullPath(args[0]);
var listPath = Path.GetFullPath(args[1]);
var iterations = args.Length > IterationsArgument ? int.Parse(args[IterationsArgument]) : DefaultIterations;
var threads = args.Length > ThreadsArgument ? int.Parse(args[ThreadsArgument]) : DefaultThreads;
var meta = JsonNode.Parse(File.ReadAllText(Path.Combine(outDir, FightFile)))!;
var log = JsonNode.Parse(File.ReadAllText(Path.Combine(outDir, LogFile)))!;
var hero = (string)meta[HeroProperty]!;
var list = File.ReadAllText(listPath);
var engine = new LocalSimEngine();

var check = await engine.CheckActionListAsync(hero, list);
var problems = (check?.Tokens ?? []).Where(t => t.Problem != null).Select(t => $"'{list.Substring(t.Start, t.Length)}' at {t.Start}: {t.Problem}").ToList();
if (check?.Error != null || problems.Count > 0)
{
    Console.WriteLine($"The action list does not check: {check?.Error}");
    foreach (var problem in problems) Console.WriteLine($"  {problem}");
    return 1;
}

var text = string.Join('\n',
    File.ReadAllText(Path.Combine(outDir, CharacterFile)).TrimEnd(),
    $"{SimProfile.Iterations}={iterations}",
    $"{SimProfile.Threads}={threads}",
    $"{SimProfile.Seed}=1",
    $"{SimProfile.LengthVariance}=0",
    File.ReadAllText(Path.Combine(outDir, DungeonFile)).TrimEnd(),
    list);
var runs = Path.Combine(outDir, RunsFolder);
Directory.CreateDirectory(runs);
var label = Path.GetFileNameWithoutExtension(listPath);
File.WriteAllText(Path.Combine(runs, $"{label}.simc"), text);
var profile = SimProfile.Parse(text);
var result = await engine.SimulateAsync(profile.Profile, profile.Settings);
File.WriteAllText(Path.Combine(runs, $"{label}.json"), JsonSerializer.Serialize(result));

var logSeconds = (double)log[FightSecondsProperty]!;
var simSeconds = result.DurationSeconds;
var report = new StringBuilder();
report.AppendLine($"{label}: {iterations} iterations, {simSeconds:F0} s fights against the log's {logSeconds:F0} s.");
var simAlive = (profile.Settings.Dungeon?.Pulls.Sum(p => p.EnemySeconds) ?? 0) / simSeconds;
report.AppendLine($"Mean enemies alive: sim {simAlive:F1}, log {(double)log[MeanAliveProperty]!:F1}.");
report.AppendLine($"Hero DPS: sim {result.MeanDps:N0} ± {result.Margin:N0}, log {(double)log[HeroDamageProperty]! / logSeconds:N0} ({result.MeanDps / ((double)log[HeroDamageProperty]! / logSeconds) - 1:+0.0%;-0.0%}).");
report.AppendLine();

var logDamage = log[DamageProperty]!.AsArray().ToDictionary(d => (int)d![IdProperty]!, d => d!);
var simDamage = (result.Abilities ?? []).GroupBy(a => a.Id).ToDictionary(g => g.Key, g => g.ToList());
report.AppendLine($"{"Damage",-34}{"ID",9}{"sim DPS",10}{"log DPS",10}{"sim hits/m",12}{"log hits/m",12}{"sim avg",10}{"log avg",10}{"sim crit",10}{"log crit",10}");
foreach (var id in simDamage.Keys.Union(logDamage.Keys)
             .OrderByDescending(id => (simDamage.TryGetValue(id, out var simEntries) ? simEntries.Sum(a => a.Dps) : 0) + (logDamage.TryGetValue(id, out var logEntry) ? (double)logEntry[DamageProperty]! / logSeconds : 0)))
{
    var simAbilities = simDamage.GetValueOrDefault(id) ?? [];
    var logAbility = logDamage.GetValueOrDefault(id);
    var simHits = simAbilities.Sum(a => a.Hits);
    var logHits = logAbility == null ? 0 : (double)logAbility[HitsProperty]!;
    var name = logAbility != null ? (string)logAbility[NameProperty]! : string.Join(" + ", simAbilities.Select(a => a.Name).Distinct());
    report.AppendLine($"{name,-34}{id,9}{simAbilities.Sum(a => a.Dps),10:N0}{(logAbility == null ? 0 : (double)logAbility[DamageProperty]! / logSeconds),10:N0}" +
                  $"{simHits / simSeconds * SimTime.SecondsPerMinute,12:F1}{logHits / logSeconds * SimTime.SecondsPerMinute,12:F1}" +
                  $"{(simHits > 0 ? simAbilities.Sum(a => a.Damage) / simHits : 0),10:N0}{(logHits > 0 ? (double)logAbility![DamageProperty]! / logHits : 0),10:N0}" +
                  $"{(simHits > 0 ? simAbilities.Sum(a => a.CritChance * a.Hits) / simHits : 0),10:P0}{(logHits > 0 ? (double)logAbility![CritsProperty]! / logHits : 0),10:P0}");
}
var byName = simDamage.Values.SelectMany(s => s).Select(a => new DamageShare(logDamage.TryGetValue(a.Id, out var logAbility) ? (string)logAbility[NameProperty]! : a.Name, a.Id, a.Dps, 0.0))
    .Concat(logDamage.Values.Select(l => new DamageShare((string)l[NameProperty]!, (int)l[IdProperty]!, 0.0, (double)l[DamageProperty]! / logSeconds)))
    .GroupBy(r => r.Name).Where(g => g.Select(r => r.Id).Distinct().Count() > 1).ToList();
if (byName.Count > 0)
{
    report.AppendLine("Damage names under more than one ID, in total:");
    foreach (var group in byName)
        report.AppendLine($"{group.Key,-34}{string.Join("+", group.Select(r => r.Id).Distinct()),18}{group.Sum(r => r.Sim),10:N0}{group.Sum(r => r.Log),10:N0}");
}
report.AppendLine();

var logCasts = log[CastsProperty]!.AsArray().ToDictionary(c => (int)c![IdProperty]!, c => c!);
var simCasts = (result.Casts ?? []).GroupBy(c => c.Id).ToDictionary(g => g.Key, g => g.ToList());
report.AppendLine($"Casts a minute (the sim's typical fight, {result.Casts?.Count ?? 0} casts):");
report.AppendLine($"{"Ability",-34}{"ID",9}{"sim",9}{"log",9}");
foreach (var id in simCasts.Keys.Union(logCasts.Keys).OrderByDescending(id => logCasts.TryGetValue(id, out var logCastEntry) ? (int)logCastEntry[CountProperty]! : simCasts[id].Count))
{
    var name = logCasts.TryGetValue(id, out var logCast) ? (string)logCast[NameProperty]! : string.Join(" + ", simCasts[id].Select(x => x.Name).Distinct());
    report.AppendLine($"{name,-34}{id,9}{(simCasts.TryGetValue(id, out var simCastList) ? simCastList.Count : 0) / simSeconds * SimTime.SecondsPerMinute,9:F2}{(logCast == null ? 0 : (int)logCast[CountProperty]!) / logSeconds * SimTime.SecondsPerMinute,9:F2}");
}
File.WriteAllText(Path.Combine(runs, $"{label}.txt"), report.ToString());
Console.Write(report.ToString());
return 0;

readonly record struct DamageShare(string Name, int Id, double Sim, double Log);
