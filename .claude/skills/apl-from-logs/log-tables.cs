#:project ../../../src/FellowshipSim.Engine/FellowshipSim.Engine.csproj
#:property PublishAot=false
#:property JsonSerializerIsReflectionEnabledByDefault=true
using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using FellowshipSim.Core;
using FellowshipSim.Core.APL;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Engine;
using FellowshipSim.Engine;
using FellowshipSim.Engine.Replay;

const string FightFile = "fight.json";
const string DungeonFightFile = "dungeon-fight.json";
const string TablesFile = "log-tables.txt";
const string CastsFile = "log-casts.txt";
const string LogFile = "log.json";
const string PlayerProperty = "player";
const string HeroProperty = "hero";
const string RawFightProperty = "rawFight";
const string FightNameProperty = "fightName";
const string PlayerNameProperty = "playerName";
const string ReportProperty = "report";
const string FightProperty = "fight";
const string StartTimeProperty = "startTime";
const string EndTimeProperty = "endTime";
const string EnemyNpcsProperty = "enemyNPCs";
const string IdProperty = "id";
const string GameIdProperty = "gameID";
const string MasterDataProperty = "master_data";
const string AbilitiesProperty = "abilities";
const string ActorsProperty = "actors";
const string NameProperty = "name";
const string PetOwnerProperty = "petOwner";
const string EnemyContactsProperty = "enemy_contacts";
const string EnemyDeathsProperty = "enemy_deaths";
const string InstanceProperty = "instance";
const string FirstProperty = "first";
const string LastProperty = "last";
const string TimestampProperty = "timestamp";
const string EventsProperty = "events";
const string TypeProperty = "type";
const string SourceIdProperty = "sourceID";
const string TargetIdProperty = "targetID";
const string TargetInstanceProperty = "targetInstance";
const string AbilityGameIdProperty = "abilityGameID";
const string TargetResourcesProperty = "targetResources";
const string MaxHitPointsProperty = "maxHitPoints";
const string HitPointsProperty = "hitPoints";
const string AmountProperty = "amount";
const string HitTypeProperty = "hitType";
const string FakeProperty = "fake";
const string SourceResourcesProperty = "sourceResources";
const string ResourcesProperty = "resources";
const string MaxProperty = "max";
const string FightSecondsProperty = "fightSeconds";
const string MeanAliveProperty = "meanAlive";
const string HeroDamageProperty = "heroDamage";
const string CastsProperty = "casts";
const string DamageProperty = "damage";
const string CountProperty = "count";
const string HitsProperty = "hits";
const string CritsProperty = "crits";
const string DamageEvent = "damage";
const string CastEvent = "cast";
const string ApplyBuffEvent = "applybuff";
const string RemoveBuffEvent = "removebuff";
const string ApplyDebuffEvent = "applydebuff";
const string RemoveDebuffEvent = "removedebuff";
const int FullHealthPercent = 100;
const double HitWindowBeforeCastSeconds = 0.05;
const double HitWindowAfterCastSeconds = 0.3;
const int PairBucketEnemies = 2;
const int SmallBucketMaxEnemies = 4;
const int MediumBucketMaxEnemies = 7;
const int ResourceStep = 10;
const int LargeResourceMax = 20;
const int TargetHealthStep = 20;
const int TargetHealthTopBucket = 80;
const int NextCastsListed = 8;
const double MinimumCastShare = 0.1;

CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;
CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
if (args.Length != 1)
{
    Console.Error.WriteLine("Usage: dotnet run .claude/skills/apl-from-logs/log-tables.cs -- <out dir>");
    return 1;
}
var outDir = Path.GetFullPath(args[0]);
var meta = JsonNode.Parse(File.ReadAllText(Path.Combine(outDir, FightFile)))!;
var player = (int)meta[PlayerProperty]!;
var hero = (string)meta[HeroProperty]!;
var vocabulary = (await new LocalSimEngine().GetVocabularyAsync(hero))!;
var auraSlugs = vocabulary.Auras.Select(a => a.Slug).ToHashSet();
var resourceSlugs = vocabulary.Resources.Select(r => r.Slug).ToHashSet();
var resources = LogResources.All.Where(r => resourceSlugs.Contains(r.Resource.AplName)).ToList();
var heroModel = Catalog.CreateHero(hero);
heroModel.Initialize();
var offGcd = heroModel.Abilities.Where(a => a.IgnoresGcd).Select(a => a.Id).ToHashSet();

using var raw = JsonDocument.Parse(File.ReadAllBytes((string)meta[RawFightProperty]!));
var root = raw.RootElement;
var fight = root.GetProperty(FightProperty);
var start = fight.GetProperty(StartTimeProperty).GetDouble();
var fightSeconds = (fight.GetProperty(EndTimeProperty).GetDouble() - start) / SimTime.MillisecondsPerSecond;
double Seconds(double timestamp) => (timestamp - start) / SimTime.MillisecondsPerSecond;
var creatureOf = fight.GetProperty(EnemyNpcsProperty).EnumerateArray().ToDictionary(x => x.GetProperty(IdProperty).GetInt32(), x => x.GetProperty(GameIdProperty).GetInt32());
bool IsBoss(int actor) => creatureOf.TryGetValue(actor, out var creatureId) && GameCreatures.ById(creatureId)?.Rank == CreatureRank.Boss;
string CreatureName(int actor) => creatureOf.TryGetValue(actor, out var creatureId) ? GameCreatures.ById(creatureId)?.Name ?? $"creature {creatureId}" : $"actor {actor}";
var abilityName = new Dictionary<int, string>();
foreach (var ability in root.GetProperty(MasterDataProperty).GetProperty(AbilitiesProperty).EnumerateArray())
    abilityName.TryAdd(ability.GetProperty(GameIdProperty).GetInt32(), ability.GetProperty(NameProperty).GetString() ?? "");
string Name(int abilityId) => abilityName.GetValueOrDefault(abilityId, abilityId.ToString());
var petOwner = new Dictionary<int, int>();
foreach (var actor in root.GetProperty(MasterDataProperty).GetProperty(ActorsProperty).EnumerateArray())
    if (actor.TryGetProperty(PetOwnerProperty, out var owner) && owner.ValueKind == JsonValueKind.Number) petOwner[actor.GetProperty(IdProperty).GetInt32()] = owner.GetInt32();
bool Mine(int source) => source == player || petOwner.GetValueOrDefault(source) == player;

var dungeonFight = JsonNode.Parse(File.ReadAllText(Path.Combine(outDir, DungeonFightFile)))!;
var spans = new Dictionary<EnemyKey, ContactSpan>();
foreach (var contact in dungeonFight[EnemyContactsProperty]!.AsArray())
    spans[new EnemyKey((int)contact![IdProperty]!, (int)contact[InstanceProperty]!)] = new ContactSpan(Seconds((double)contact[FirstProperty]!), Seconds((double)contact[LastProperty]!));
var deaths = new Dictionary<EnemyKey, double>();
foreach (var death in dungeonFight[EnemyDeathsProperty]!.AsArray())
    deaths.TryAdd(new EnemyKey((int)death![IdProperty]!, (int?)death[InstanceProperty] ?? 1), Seconds((double)death[TimestampProperty]!));

var events = root.GetProperty(EventsProperty).EnumerateArray().ToList();
int Int(JsonElement element, string name, int fallback) => element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number ? value.GetInt32() : fallback;
foreach (var entry in events)
{
    if (entry.GetProperty(TypeProperty).GetString() != DamageEvent || !Mine(Int(entry, SourceIdProperty, -1))) continue;
    var key = new EnemyKey(Int(entry, TargetIdProperty, -1), Int(entry, TargetInstanceProperty, 1));
    if (!creatureOf.ContainsKey(key.Target)) continue;
    var second = Seconds(entry.GetProperty(TimestampProperty).GetDouble());
    spans[key] = spans.TryGetValue(key, out var span) ? new ContactSpan(Math.Min(span.From, second), Math.Max(span.To, second)) : new ContactSpan(second, second);
}
var combat = spans.Select(kv => new EnemyCombat(kv.Key, kv.Value.From, deaths.TryGetValue(kv.Key, out var death) ? Math.Max(death, kv.Value.From) : kv.Value.To, IsBoss(kv.Key.Target))).ToList();
int Alive(double second) => combat.Count(c => c.From <= second && c.To > second);
bool BossUp(double second) => combat.Any(c => c.Boss && c.From <= second && c.To > second);

var buffs = new Dictionary<int, double>();
var uptime = new Dictionary<int, double>();
var health = new Dictionary<EnemyKey, double>();
var debuffs = new HashSet<Debuff>();
var casts = new List<Cast>();
var hits = new List<Hit>();
foreach (var entry in events)
{
    var type = entry.GetProperty(TypeProperty).GetString()!;
    var second = Seconds(entry.GetProperty(TimestampProperty).GetDouble());
    var source = Int(entry, SourceIdProperty, -1);
    var target = Int(entry, TargetIdProperty, -1);
    var ability = Int(entry, AbilityGameIdProperty, 0);
    var targetInstance = Int(entry, TargetInstanceProperty, 1);
    if (creatureOf.ContainsKey(target) && entry.TryGetProperty(TargetResourcesProperty, out var targetResources) && targetResources.TryGetProperty(MaxHitPointsProperty, out var maxHitPoints) && maxHitPoints.GetDouble() > 0)
        health[new EnemyKey(target, targetInstance)] = Percentage.PerFraction * targetResources.GetProperty(HitPointsProperty).GetDouble() / maxHitPoints.GetDouble();
    if (target == player && type == ApplyBuffEvent) buffs.TryAdd(ability, second);
    if (target == player && type == RemoveBuffEvent && buffs.Remove(ability, out var since)) uptime[ability] = uptime.GetValueOrDefault(ability) + second - since;
    if (Mine(source) && creatureOf.ContainsKey(target))
    {
        var debuff = new Debuff(target, targetInstance, ability);
        if (type == ApplyDebuffEvent) debuffs.Add(debuff);
        if (type == RemoveDebuffEvent) debuffs.Remove(debuff);
    }
    if (type == DamageEvent && Mine(source) && creatureOf.ContainsKey(target))
        hits.Add(new Hit(second, ability, target, targetInstance, entry.GetProperty(AmountProperty).GetDouble(),
            Int(entry, HitTypeProperty, 0) is ReplayScriptBuilder.HitTypeCrit or ReplayScriptBuilder.HitTypeGrievousCrit));
    if (type != CastEvent || source != player || entry.TryGetProperty(FakeProperty, out var fake) && fake.ValueKind == JsonValueKind.True) continue;
    var amounts = new Dictionary<string, double>();
    if (entry.TryGetProperty(SourceResourcesProperty, out var sourceResources) && sourceResources.TryGetProperty(ResourcesProperty, out var list))
        foreach (var reading in list.EnumerateArray())
            foreach (var logged in resources.Where(x => x.LogResourceType == reading.GetProperty(TypeProperty).GetInt32()))
            {
                var amount = reading.GetProperty(AmountProperty).GetDouble();
                var max = reading.TryGetProperty(MaxProperty, out var maxValue) ? maxValue.GetDouble() : 0;
                amounts[logged.Resource.AplName] = logged.ShareOfMaximum ? (max > 0 ? amount / max * logged.Resource.Max : 0) : amount * logged.Scale;
            }
    var onEnemy = creatureOf.ContainsKey(target);
    casts.Add(new Cast(second, ability, Name(ability), amounts, target, targetInstance, onEnemy ? health.GetValueOrDefault(new EnemyKey(target, targetInstance), FullHealthPercent) : -1,
        onEnemy && IsBoss(target), Alive(second), BossUp(second), buffs.Keys.ToHashSet(),
        onEnemy ? debuffs.Where(d => d.Target == target && d.Instance == targetInstance).Select(d => d.Ability).ToHashSet() : []));
}
foreach (var (ability, since) in buffs) uptime[ability] = uptime.GetValueOrDefault(ability) + fightSeconds - since;

var hitsByAbility = hits.GroupBy(h => h.Ability).ToDictionary(g => g.Key, g => g.OrderBy(h => h.AtSecond).ToList());
int EnemiesHit(Cast cast) => hitsByAbility.TryGetValue(cast.Ability, out var abilityHits)
    ? abilityHits.Where(h => h.AtSecond >= cast.AtSecond - HitWindowBeforeCastSeconds && h.AtSecond <= cast.AtSecond + HitWindowAfterCastSeconds).Select(h => new EnemyKey(h.Target, h.Instance)).Distinct().Count() : 0;
var enemiesHit = casts.ToDictionary(c => c, EnemiesHit);

string Bucket(int enemies) => enemies <= 1 ? "1" : enemies == PairBucketEnemies ? "2" : enemies <= SmallBucketMaxEnemies ? "3-4" : enemies <= MediumBucketMaxEnemies ? "5-7" : "8+";
string[] buckets = ["1", "2", "3-4", "5-7", "8+"];
string Counts<T>(IEnumerable<T> values) where T : notnull => string.Join("  ", values.GroupBy(v => v).OrderBy(g => g.Key).Select(g => $"{g.Key}:{g.Count()}"));
string Slug(int buffId) => AplNames.Slug(Name(buffId));
var heroDamage = hits.Sum(h => h.Amount);

var tables = new StringBuilder();
tables.AppendLine($"{meta[FightNameProperty]}, {fightSeconds:F0} s. {meta[PlayerNameProperty]} ({player}), {hero}. Report {meta[ReportProperty]} fight {meta[FightProperty]}.");
tables.AppendLine($"Hero DPS {heroDamage / fightSeconds:N0}. {casts.Count} casts. Mean enemies alive {Enumerable.Range(0, (int)fightSeconds).Average(s => (double)Alive(s)):F1}; a boss is up {Enumerable.Range(0, (int)fightSeconds).Count(s => BossUp(s))} s.");
tables.AppendLine($"Resources at cast: {string.Join(", ", resources.Select(r => $"{r.Resource.AplName} (log type {r.LogResourceType})"))}.");
tables.AppendLine();
tables.AppendLine("== Casts");
tables.AppendLine($"{"Ability",-28}{"n",6}{"/min",7}" + string.Concat(resources.Select(r => $"{r.Resource.AplName,14}")) + $"{"alive",7}{"hit",6}{"tgtHP",7}{"bossUp",8}{"onBoss",8}");
foreach (var group in casts.GroupBy(c => c.Name).OrderByDescending(g => g.Count()))
{
    var groupCasts = group.ToList();
    var onEnemy = groupCasts.Where(c => c.TargetHealth >= 0).ToList();
    tables.Append($"{group.Key,-28}{groupCasts.Count,6}{groupCasts.Count / fightSeconds * SimTime.SecondsPerMinute,7:F2}");
    foreach (var logResource in resources) tables.Append($"{(groupCasts.Any(c => c.Resources.ContainsKey(logResource.Resource.AplName)) ? groupCasts.Where(c => c.Resources.ContainsKey(logResource.Resource.AplName)).Average(c => c.Resources[logResource.Resource.AplName]) : double.NaN),14:F1}");
    tables.AppendLine($"{groupCasts.Average(c => c.Alive),7:F1}{groupCasts.Average(c => enemiesHit[c]),6:F1}{(onEnemy.Count > 0 ? onEnemy.Average(c => c.TargetHealth) : double.NaN),7:F0}{groupCasts.Count(c => c.BossUp),8}{groupCasts.Count(c => c.OnBoss),8}");
}

tables.AppendLine();
tables.AppendLine("== Casts a minute by enemies alive, over the seconds with that many alive");
foreach (var boss in new[] { true, false })
{
    var seconds = buckets.ToDictionary(b => b, b => (double)Enumerable.Range(0, (int)fightSeconds).Count(s => Alive(s) > 0 && BossUp(s) == boss && Bucket(Alive(s)) == b));
    tables.AppendLine(boss ? "Boss up:" : "Trash only:");
    tables.AppendLine($"  {"Ability",-28}" + string.Concat(buckets.Select(b => $"{b + " (" + seconds[b] + "s)",14}")));
    foreach (var group in casts.Where(c => c.Alive > 0 && c.BossUp == boss).GroupBy(c => c.Name).OrderByDescending(g => g.Count()))
        tables.AppendLine($"  {group.Key,-28}" + string.Concat(buckets.Select(b => $"{(seconds[b] > 0 ? group.Count(c => Bucket(c.Alive) == b) / seconds[b] * SimTime.SecondsPerMinute : 0),14:F2}")));
}

tables.AppendLine();
tables.AppendLine($"== Each ability's casts: resources, enemies alive and hit, target health (20% steps), and the next cast on the global cooldown (passing over {string.Join(", ", offGcd.Select(Name))})");
foreach (var group in casts.GroupBy(c => c.Name).OrderByDescending(g => g.Count()))
{
    var groupCasts = group.ToList();
    tables.AppendLine($"{group.Key} ({groupCasts.Count}):");
    foreach (var logResource in resources)
        if (groupCasts.Any(c => c.Resources.ContainsKey(logResource.Resource.AplName)))
            tables.AppendLine($"  {logResource.Resource.AplName}: {Counts(groupCasts.Where(c => c.Resources.ContainsKey(logResource.Resource.AplName)).Select(c => (int)Math.Round(logResource.Resource.Max > LargeResourceMax ? Math.Floor(c.Resources[logResource.Resource.AplName] / ResourceStep) * ResourceStep : c.Resources[logResource.Resource.AplName])))}");
    tables.AppendLine($"  alive: {string.Join("  ", buckets.Select(b => $"{b}:{groupCasts.Count(c => Bucket(c.Alive) == b)}"))}");
    tables.AppendLine($"  hit: {string.Join("  ", buckets.Select(b => $"{b}:{groupCasts.Count(c => enemiesHit[c] > 0 && Bucket(enemiesHit[c]) == b)}"))}  none:{groupCasts.Count(c => enemiesHit[c] == 0)}");
    var onEnemy = groupCasts.Where(c => c.TargetHealth >= 0).ToList();
    if (onEnemy.Count > 0) tables.AppendLine($"  target health: {Counts(onEnemy.Select(c => (int)Math.Min(TargetHealthTopBucket, Math.Floor(c.TargetHealth / TargetHealthStep) * TargetHealthStep)))}; boss target {groupCasts.Count(c => c.OnBoss)}");
    var next = new List<string>();
    foreach (var groupCast in groupCasts)
    {
        var nextIndex = casts.IndexOf(groupCast) + 1;
        while (nextIndex < casts.Count && offGcd.Contains(casts[nextIndex].Ability)) nextIndex++;
        if (nextIndex < casts.Count) next.Add(casts[nextIndex].Name);
    }
    tables.AppendLine($"  next: {string.Join("  ", next.GroupBy(n => n).OrderByDescending(n => n.Count()).Take(NextCastsListed).Select(n => $"{n.Key}:{n.Count()}"))}");
}

tables.AppendLine();
tables.AppendLine("== The player's buffs at each ability's casts, against the buff's uptime (buffs up at 10% of the casts or more, the largest gap first)");
tables.AppendLine("An action-list name in [brackets] is not in the hero's vocabulary.");
foreach (var group in casts.GroupBy(c => c.Name).OrderByDescending(g => g.Count()))
{
    var groupCasts = group.ToList();
    var rows = groupCasts.SelectMany(c => c.Buffs).GroupBy(b => b).Where(b => b.Count() >= MinimumCastShare * groupCasts.Count)
        .OrderByDescending(b => Math.Abs((double)b.Count() / groupCasts.Count - uptime.GetValueOrDefault(b.Key) / fightSeconds)).ToList();
    if (rows.Count == 0) continue;
    tables.AppendLine($"{group.Key} ({groupCasts.Count}):");
    foreach (var buff in rows)
    {
        var slug = Slug(buff.Key);
        tables.AppendLine($"  {Name(buff.Key),-32}{(auraSlugs.Contains(slug) ? slug : $"[{slug}]"),-36}{buff.Key,9}  at cast {(double)buff.Count() / groupCasts.Count,5:P0}  uptime {uptime.GetValueOrDefault(buff.Key) / fightSeconds,5:P0}");
    }
}

tables.AppendLine();
tables.AppendLine("== The player's debuffs on the target at each ability's casts on an enemy (debuffs up at 10% of the casts or more)");
foreach (var group in casts.Where(c => c.TargetHealth >= 0).GroupBy(c => c.Name).OrderByDescending(g => g.Count()))
{
    var groupCasts = group.ToList();
    var rows = groupCasts.SelectMany(c => c.TargetDebuffs).GroupBy(d => d).Where(d => d.Count() >= MinimumCastShare * groupCasts.Count).OrderByDescending(d => d.Count()).ToList();
    if (rows.Count == 0) continue;
    tables.AppendLine($"{group.Key} ({groupCasts.Count} on an enemy):");
    foreach (var debuff in rows)
    {
        var slug = Slug(debuff.Key);
        tables.AppendLine($"  {Name(debuff.Key),-32}{(auraSlugs.Contains(slug) ? slug : $"[{slug}]"),-36}{debuff.Key,9}  at cast {(double)debuff.Count() / groupCasts.Count,5:P0}");
    }
}

tables.AppendLine();
tables.AppendLine("== Damage by damage ID");
tables.AppendLine($"{"Damage",-34}{"ID",9}{"DPS",10}{"hits/min",10}{"avg hit",10}{"crit",7}");
foreach (var group in hits.GroupBy(h => h.Ability).OrderByDescending(g => g.Sum(h => h.Amount)))
    tables.AppendLine($"{Name(group.Key),-34}{group.Key,9}{group.Sum(h => h.Amount) / fightSeconds,10:N0}{group.Count() / fightSeconds * SimTime.SecondsPerMinute,10:F1}{group.Average(h => h.Amount),10:N0}{(double)group.Count(h => h.Crit) / group.Count(),7:P0}");
File.WriteAllText(Path.Combine(outDir, TablesFile), tables.ToString());

var sequence = new StringBuilder();
foreach (var cast in casts)
    sequence.AppendLine($"{cast.AtSecond,8:F2} {cast.Name,-26}" + string.Concat(resources.Select(r => $" {r.Resource.AplName}={(cast.Resources.TryGetValue(r.Resource.AplName, out var resourceValue) ? resourceValue.ToString("F0") : "-"),-4}")) +
                        $" alive={cast.Alive,-3} hit={enemiesHit[cast],-3} hp={(cast.TargetHealth >= 0 ? cast.TargetHealth.ToString("F0") : "-"),-4} {(cast.BossUp ? "BOSS" : "    ")} {(cast.TargetHealth >= 0 ? CreatureName(cast.Target) : "")}");
File.WriteAllText(Path.Combine(outDir, CastsFile), sequence.ToString());

File.WriteAllText(Path.Combine(outDir, LogFile), new JsonObject
{
    [FightSecondsProperty] = fightSeconds,
    [MeanAliveProperty] = combat.Sum(c => Math.Max(0, Math.Min(c.To, fightSeconds) - Math.Max(c.From, 0))) / fightSeconds,
    [HeroDamageProperty] = heroDamage,
    [CastsProperty] = new JsonArray(casts.GroupBy(c => c.Ability).Select(g => (JsonNode)new JsonObject { [IdProperty] = g.Key, [NameProperty] = Name(g.Key), [CountProperty] = g.Count() }).ToArray()),
    [DamageProperty] = new JsonArray(hits.GroupBy(h => h.Ability).Select(g => (JsonNode)new JsonObject
    {
        [IdProperty] = g.Key, [NameProperty] = Name(g.Key), [DamageProperty] = g.Sum(h => h.Amount), [HitsProperty] = g.Count(), [CritsProperty] = g.Count(h => h.Crit),
    }).ToArray()),
}.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));

Console.WriteLine($"Hero DPS {heroDamage / fightSeconds:N0}, {casts.Count} casts, {fightSeconds:F0} s.");
Console.WriteLine($"Wrote {Path.Combine(outDir, TablesFile)}, log-casts.txt and log.json.");
return 0;

readonly record struct EnemyKey(int Target, int Instance);

readonly record struct ContactSpan(double From, double To);

readonly record struct EnemyCombat(EnemyKey Key, double From, double To, bool Boss);

readonly record struct Debuff(int Target, int Instance, int Ability);

readonly record struct Hit(double AtSecond, int Ability, int Target, int Instance, double Amount, bool Crit);

record Cast(double AtSecond, int Ability, string Name, Dictionary<string, double> Resources, int Target, int TargetInstance, double TargetHealth,
    bool OnBoss, int Alive, bool BossUp, HashSet<int> Buffs, HashSet<int> TargetDebuffs);
