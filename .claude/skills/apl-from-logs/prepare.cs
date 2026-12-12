#:project ../../../src/FellowshipSim.Engine/FellowshipSim.Engine.csproj
#:package Microsoft.Extensions.Configuration.EnvironmentVariables
#:package Microsoft.Extensions.Configuration.UserSecrets
#:property PublishAot=false
#:property JsonSerializerIsReflectionEnabledByDefault=true
using System.Text.Json;
using System.Text.Json.Nodes;
using FellowshipSim.Core;
using FellowshipSim.Core.Import;
using FellowshipSim.Engine.Replay;
using FellowshipSim.Logs;
using Microsoft.Extensions.Configuration;

const string ClientIdVariable = "FELLOWSHIPLOGS_CLIENT_ID";
const string ClientSecretVariable = "FELLOWSHIPLOGS_CLIENT_SECRET";
const string DungeonFightFile = "dungeon-fight.json";
const string DungeonFile = "dungeon.simc";
const string CharacterFile = "character.simc";
const string FightFile = "fight.json";
const string EntryPointDirectoryKey = "EntryPointFileDirectoryPath";
const string SourceFolder = "src";
const string CoreProject = "FellowshipSim.Core";
const string DataFolder = "data";
const string EventsProperty = "events";
const string TypeProperty = "type";
const string SourceIdProperty = "sourceID";
const string CombatantInfoEvent = "combatantinfo";
const string ReportProperty = "report";
const string FightProperty = "fight";
const string FightNameProperty = "fightName";
const string DurationSecondsProperty = "durationSeconds";
const string PlayerProperty = "player";
const string PlayerNameProperty = "playerName";
const string HeroProperty = "hero";
const string CurrentPatchProperty = "currentPatch";
const string RawFightProperty = "rawFight";
const int MinArguments = 2;
const int ArgumentsWithPlayer = 3;
const int HttpTimeoutMinutes = 5;

if (args.Length is < MinArguments or > ArgumentsWithPlayer)
{
    Console.Error.WriteLine("Usage: dotnet run .claude/skills/apl-from-logs/prepare.cs -- <report link> [<player id or name>] <out dir>");
    return 1;
}
var link = ReportLink.Parse(args[0]);
var playerArg = args.Length == ArgumentsWithPlayer ? args[1] : link.PlayerId?.ToString();
var outDir = Path.GetFullPath(args[^1]);
if (link.FightId is not { } fightId)
{
    Console.Error.WriteLine("The link names no fight: open the fight on FellowshipLogs and copy its link.");
    return 1;
}
Directory.CreateDirectory(outDir);

var configuration = new ConfigurationBuilder().AddUserSecrets("simfell").AddEnvironmentVariables().Build();
var id = configuration[ClientIdVariable];
var secret = configuration[ClientSecretVariable];
if (string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(secret))
{
    Console.Error.WriteLine($"No FellowshipLogs credentials: set {ClientIdVariable} and {ClientSecretVariable} " +
                            "in the environment or with dotnet user-secrets set <key> <value> --id simfell.");
    return 1;
}
using var http = new HttpClient { Timeout = TimeSpan.FromMinutes(HttpTimeoutMinutes) };
var client = new FellowshipLogsClient(http, id, secret);

var summary = await client.GetSummaryAsync(link.ReportCode);
var fight = summary.Fights.FirstOrDefault(f => f.Id == fightId);
if (fight == null)
{
    Console.Error.WriteLine($"Report {link.ReportCode} has no fight {fightId}.");
    return 1;
}
var player = playerArg == null ? null
    : int.TryParse(playerArg, out var playerId) ? fight.Players.FirstOrDefault(p => p.Id == playerId)
    : fight.Players.FirstOrDefault(p => p.Name.Trim().Equals(playerArg.Trim(), StringComparison.OrdinalIgnoreCase));
if (player == null)
{
    Console.Error.WriteLine($"Name the player: {string.Join(", ", fight.Players.Select(p => $"{p.Id} {p.Name} ({p.Hero})"))}.");
    return 1;
}
var hero = Catalog.Heroes.Keys.FirstOrDefault(h => h.Equals(player.Hero, StringComparison.OrdinalIgnoreCase));
if (hero == null)
{
    Console.Error.WriteLine($"{player.Name} plays {player.Hero}, and the engine has no such hero (it has {string.Join(", ", Catalog.Heroes.Keys)}).");
    return 1;
}
var currentPatch = GamePatch.Current.Covers(DateTimeOffset.FromUnixTimeMilliseconds(summary.StartTime).UtcDateTime, summary.LogVersion);

var root = AppContext.GetData(EntryPointDirectoryKey) is string scriptDir ? scriptDir : Environment.CurrentDirectory;
while (!Directory.Exists(Path.Combine(root, SourceFolder, CoreProject))) root = Path.GetDirectoryName(root) ?? throw new DirectoryNotFoundException("No SimFell checkout above the script.");
var library = new ReplayLibrary(Path.Combine(root, DataFolder));
Directory.CreateDirectory(library.FightsDirectory);
var rawFight = await library.GetRawFightFileAsync(client, link.ReportCode, fightId, player.Id, new Progress<string>(Console.Error.WriteLine));

var dungeonFight = await client.GetDungeonFightAsync(link.ReportCode, fightId);
File.WriteAllText(Path.Combine(outDir, DungeonFightFile), dungeonFight.ToJsonString());
using (var dungeonDocument = JsonSerializer.SerializeToDocument(dungeonFight))
    File.WriteAllText(Path.Combine(outDir, DungeonFile), DungeonReader.FromFight(dungeonDocument.RootElement).Format());

JsonObject? combatant = null;
using (var raw = JsonDocument.Parse(File.ReadAllBytes(rawFight)))
{
    foreach (var entry in raw.RootElement.GetProperty(EventsProperty).EnumerateArray())
    {
        if (entry.GetProperty(TypeProperty).GetString() != CombatantInfoEvent || !entry.TryGetProperty(SourceIdProperty, out var sourceId) || sourceId.GetInt32() != player.Id) continue;
        combatant = JsonNode.Parse(entry.GetRawText())!.AsObject();
        break;
    }
}
if (combatant == null)
{
    Console.Error.WriteLine($"The raw fight has no combatantinfo of player {player.Id}.");
    return 1;
}
var build = CharacterReader.FromCombatantInfo(combatant, player.Name, hero);
File.WriteAllText(Path.Combine(outDir, CharacterFile), new SimcProfile(build, "").Format());

File.WriteAllText(Path.Combine(outDir, FightFile), new JsonObject
{
    [ReportProperty] = link.ReportCode,
    [FightProperty] = fightId,
    [FightNameProperty] = fight.Name,
    [DurationSecondsProperty] = fight.DurationSeconds,
    [PlayerProperty] = player.Id,
    [PlayerNameProperty] = player.Name,
    [HeroProperty] = hero,
    [CurrentPatchProperty] = currentPatch,
    [RawFightProperty] = rawFight,
}.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));

Console.WriteLine($"{fight.Name}, {fight.DurationSeconds:F0} s: {player.Name} ({player.Id}), {hero}.{(currentPatch ? "" : $" The report is from before patch {GamePatch.Current.Name}.")}");
Console.WriteLine($"Raw fight: {rawFight}");
Console.WriteLine($"Prepared: {outDir}");
return 0;
