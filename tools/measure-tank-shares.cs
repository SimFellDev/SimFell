#:project ../src/FellowshipSim.Engine/FellowshipSim.Engine.csproj
#:property PublishAot=false
using System.Text.Json;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Import;
using FellowshipSim.Engine.Replay;

var root = Path.GetDirectoryName((string)AppContext.GetData("EntryPointFileDirectoryPath")!)!;
const string DataFolder = "data";
const string FightsFolder = "fights";
var folder = args.Length > 0 ? args[0] : Path.Combine(root, DataFolder, FightsFolder);
var files = Directory.GetFiles(folder, FightFilePattern).Where(f => !Path.GetFileName(f).Contains(SliceMarker)).Order().ToList();

var classes = new Dictionary<int, DamageTakenClass>();
foreach (var creature in GameCreatures.All)
{
    foreach (var slot in creature.Abilities)
    {
        foreach (var hit in slot.Hits)
        {
            if (hit.Healing) continue;
            var damageClass = DamageTakenShares.ClassOf(hit.School ?? DamageSchool.Physical, hit.Preset?.Flags ?? EffectCalculationFlags.None);
            classes.TryAdd(slot.AbilityId, damageClass);
            classes.TryAdd(LogIds.Effect(hit.EffectId), damageClass);
        }
    }
}

var byHero = new Dictionary<string, Tally>();
var unmapped = new Dictionary<string, UnmappedHits>();
var revivals = new List<Revival>();
var wipesWithoutResurrect = new List<string>();
var avoidedImputed = 0;
var avoidedNoLanded = 0;
foreach (var file in files)
{
    var bytes = File.ReadAllBytes(file);
    var party = FightParty.Read(bytes);
    using var doc = JsonDocument.Parse(bytes, new JsonDocumentOptions { MaxDepth = JsonDocumentMaxDepth });
    var rootElement = doc.RootElement;
    var fight = rootElement.GetProperty(FightProperty);
    var players = fight.GetProperty(FriendlyPlayersProperty).EnumerateArray().Select(p => (int)p.GetDouble()).ToHashSet();
    var types = new Dictionary<int, int>();
    var names = new Dictionary<int, string>();
    foreach (var abilityRecord in rootElement.GetProperty(MasterDataProperty).GetProperty(AbilitiesProperty).EnumerateArray())
    {
        var id = (int)abilityRecord.GetProperty(GameIdProperty).GetDouble();
        types[id] = abilityRecord.TryGetProperty(TypeProperty, out var typeElement) && int.TryParse(typeElement.ToString(), out var type) ? type : 0;
        names[id] = abilityRecord.TryGetProperty(NameProperty, out var nameElement) ? nameElement.GetString() ?? "" : "";
    }
    var events = rootElement.GetProperty(EventsProperty);
    var label = Path.GetFileName(file).Replace(RawFileSuffix, "");

    var avoided = new HashSet<int>();
    foreach (var logEvent in events.EnumerateArray())
    {
        if (Str(logEvent, TypeProperty) == DamageType && IsAvoided(Int(logEvent, HitTypeProperty)) && players.Contains(Int(logEvent, TargetIdProperty))) avoided.Add(Int(logEvent, AbilityGameIdProperty));
    }
    DamageTakenClass ClassOf(int ability)
    {
        if (classes.TryGetValue(ability, out var mapped)) return mapped;
        if (types.GetValueOrDefault(ability) == IncomingHitTerms.MagicAbilityType) return DamageTakenClass.Magic;
        return avoided.Contains(ability) ? DamageTakenClass.PhysicalAutoAttack : DamageTakenClass.Physical;
    }

    var tanks = party.Members.Where(m => GameHeroData.ByName(m.Hero)?.Role == Role.Tank).ToDictionary(m => m.ActorId);
    var fightTallies = tanks.ToDictionary(t => t.Key, t => new Tally());
    var alive = party.Members.ToDictionary(m => m.ActorId, _ => true);
    double? wipedAt = null;
    double? revivedFrom = null;
    var resurrects = new List<string>();
    var start = fight.GetProperty(StartTimeProperty).GetDouble();
    foreach (var logEvent in events.EnumerateArray())
    {
        var type = Str(logEvent, TypeProperty);
        var source = Int(logEvent, SourceIdProperty);
        var target = Int(logEvent, TargetIdProperty);
        var ability = Int(logEvent, AbilityGameIdProperty);
        var timestamp = Num(logEvent, TimestampProperty);
        if (type == DeathType && alive.ContainsKey(target))
        {
            alive[target] = false;
            if (alive.Values.All(a => !a)) wipedAt = timestamp;
        }
        else if (type == ResurrectType && alive.ContainsKey(target))
        {
            if (wipedAt is { } at)
            {
                revivals.Add(new Revival($"{label} at {(at - start) / SimTime.MillisecondsPerSecond:F1} s", (timestamp - at) / SimTime.MillisecondsPerSecond));
                wipedAt = null;
                revivedFrom = at;
            }
            alive[target] = true;
            if (revivedFrom is { } from)
                resurrects.Add($"{(timestamp - from) / SimTime.MillisecondsPerSecond:F3} s resurrect of {party.Members.First(m => m.ActorId == target).Hero} (source {source}, ability {ability})");
        }
        else if (alive.TryGetValue(source, out var living) && !living && type != DeathType
            && logEvent.TryGetProperty(SourceResourcesProperty, out var res) && res.TryGetProperty(HitPointsProperty, out var hp) && hp.GetDouble() > 0)
        {
            if (wipedAt is { } at)
            {
                revivals.Add(new Revival($"{label} at {(at - start) / SimTime.MillisecondsPerSecond:F1} s (first sign of life, {type})", (timestamp - at) / SimTime.MillisecondsPerSecond));
                wipedAt = null;
                revivedFrom = at;
            }
            alive[source] = true;
            if (revivedFrom is { } from)
                resurrects.Add($"{(timestamp - from) / SimTime.MillisecondsPerSecond:F3} s {party.Members.First(m => m.ActorId == source).Hero} alive at a {type} event");
        }
        if (revivedFrom is { } back && alive.Values.All(a => a))
        {
            Console.WriteLine($"{label}: after the wipe at {(back - start) / SimTime.MillisecondsPerSecond:F1} s: {string.Join("; ", resurrects)}");
            resurrects.Clear();
            revivedFrom = null;
        }
        if (!fightTallies.TryGetValue(target, out var tally)) continue;
        if (type == DamageType && !players.Contains(source) && source >= 0)
        {
            var damageClass = ClassOf(ability);
            var amount = Num(logEvent, AmountProperty);
            var absorbed = Num(logEvent, AbsorbedProperty);
            if (IsAvoided(Int(logEvent, HitTypeProperty)))
            {
                var avoidedHits = tally.Avoided.GetValueOrDefault(ability);
                tally.Avoided[ability] = new AvoidedHits(avoidedHits.Count + 1, damageClass);
                continue;
            }
            var unmitigated = logEvent.TryGetProperty(UnmitigatedAmountProperty, out var unmitigatedElement) ? unmitigatedElement.GetDouble() : amount + Num(logEvent, MitigatedProperty) + absorbed;
            tally.Add(damageClass, amount, unmitigated, 0, Math.Min(absorbed, amount));
            var landedHits = tally.Landed.GetValueOrDefault(ability);
            tally.Landed[ability] = new LandedHits(landedHits.Count + 1, landedHits.Unmitigated + unmitigated);
            if (!classes.ContainsKey(ability))
            {
                var key = $"{ability} {names.GetValueOrDefault(ability)} ({damageClass})";
                var unmappedHits = unmapped.GetValueOrDefault(key);
                unmapped[key] = new UnmappedHits(unmappedHits.Hits + 1, unmappedHits.Unmitigated + unmitigated);
            }
        }
        else if (type == AbsorbedType && source != target && !players.Contains(Int(logEvent, AttackerIdProperty)))
            tally.Add(ClassOf(Int(logEvent, ExtraAbilityGameIdProperty)), 0, 0, Num(logEvent, AmountProperty), 0);
        else if (type == HealType && source == target) tally.OwnHeals += Num(logEvent, AmountProperty);
    }
    if (revivedFrom is { } partly) Console.WriteLine($"{label}: resurrects after the wipe at {(partly - start) / SimTime.MillisecondsPerSecond:F1} s, not every member: {string.Join("; ", resurrects)}");
    if (wipedAt is { } never) wipesWithoutResurrect.Add($"{label} at {(never - start) / SimTime.MillisecondsPerSecond:F1} s");
    foreach (var (id, fightTally) in fightTallies)
    {
        foreach (var (ability, (count, damageClass)) in fightTally.Avoided)
        {
            if (fightTally.Landed.TryGetValue(ability, out var landed) && landed.Count > 0)
            {
                fightTally.Add(damageClass, 0, count * landed.Unmitigated / landed.Count, 0, 0);
                avoidedImputed += count;
            }
            else avoidedNoLanded += count;
        }
        var hero = tanks[id].Hero;
        if (!byHero.TryGetValue(hero, out var all)) byHero[hero] = all = new Tally();
        all.Merge(fightTally);
        all.Fights.Add(label);
        var shares = fightTally.Shares();
        Console.WriteLine($"{label} {hero} ({tanks[id].Name}): amount {fightTally.Amount.Sum():F0}, unmitigated {fightTally.Unmitigated.Sum():F0}, other absorbs {fightTally.OtherAbsorbs.Sum():F0}, own heals {fightTally.OwnHeals:F0}, restores {fightTally.Restores.Sum():F0}; shares {shares[0]:F4} / {shares[1]:F4} / {shares[MagicIndex]:F4}, all {fightTally.AllShare():F4}");
    }
}

Console.WriteLine();
Console.WriteLine("== TankMemberShares (physical auto attack / physical / magic)");
foreach (var (hero, heroTally) in byHero.OrderBy(h => h.Key))
{
    var shares = heroTally.Shares();
    var perHit = heroTally.SharesWithRestoresByClass();
    Console.WriteLine($"{hero}: {heroTally.Fights.Count} fights; shares {shares[0]:F4} / {shares[1]:F4} / {shares[MagicIndex]:F4}; all classes {heroTally.AllShare():F4}");
    Console.WriteLine($"   unmitigated by class {heroTally.Unmitigated[0]:F0} / {heroTally.Unmitigated[1]:F0} / {heroTally.Unmitigated[MagicIndex]:F0}; amount {heroTally.Amount[0]:F0} / {heroTally.Amount[1]:F0} / {heroTally.Amount[MagicIndex]:F0}; other absorbs {heroTally.OtherAbsorbs[0]:F0} / {heroTally.OtherAbsorbs[1]:F0} / {heroTally.OtherAbsorbs[MagicIndex]:F0}");
    Console.WriteLine($"   own heals {heroTally.OwnHeals:F0}; restores by class {heroTally.Restores[0]:F0} / {heroTally.Restores[1]:F0} / {heroTally.Restores[MagicIndex]:F0}; with each class's own restores {perHit[0]:F4} / {perHit[1]:F4} / {perHit[MagicIndex]:F4}");
    Console.WriteLine($"   fights: {string.Join(", ", heroTally.Fights)}");
}
Console.WriteLine($"   avoided hits (miss, dodge, parry) with the mean landed raw amount of their ability: {avoidedImputed}; with no landed hit of their ability, left out: {avoidedNoLanded}");
Console.WriteLine();
Console.WriteLine("== Hits of abilities of no creature (the log's rule), by unmitigated");
foreach (var (key, hits) in unmapped.OrderByDescending(x => x.Value.Unmitigated).Take(UnmappedAbilitiesListed)) Console.WriteLine($"{hits.Unmitigated,14:F0} {hits.Hits,6} {key}");
Console.WriteLine($"   all: {unmapped.Values.Sum(v => v.Hits)} hits, unmitigated {unmapped.Values.Sum(v => v.Unmitigated):F0}");
Console.WriteLine();
Console.WriteLine("== PartyRevival: every member dead, then the first resurrect");
if (revivals.Count == 0 && wipesWithoutResurrect.Count == 0) Console.WriteLine($"   no file of the {files.Count} has every member dead at one time");
foreach (var (fightLabel, seconds) in revivals) Console.WriteLine($"{seconds,8:F3} s  {fightLabel}");
foreach (var fightLabel in wipesWithoutResurrect) Console.WriteLine($"   no resurrect after: {fightLabel}");
return 0;

static string Str(JsonElement logEvent, string property) => logEvent.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString()! : "";
static double Num(JsonElement logEvent, string property) => logEvent.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.Number ? value.GetDouble() : 0;
static bool IsAvoided(int hitType) => hitType is (int)RawHitType.Miss or (int)RawHitType.Dodge or (int)RawHitType.Parry;
static int Int(JsonElement logEvent, string property) => logEvent.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.Number ? (int)value.GetDouble() : -1;

readonly record struct LandedHits(int Count, double Unmitigated);

readonly record struct AvoidedHits(int Count, DamageTakenClass Class);

partial class Program
{
    const string FightFilePattern = "*_fight*.raw.json";
    const string SliceMarker = "_p";
    const string RawFileSuffix = ".raw.json";
    const int JsonDocumentMaxDepth = 256;
    const string FightProperty = "fight";
    const string FriendlyPlayersProperty = "friendlyPlayers";
    const string MasterDataProperty = "master_data";
    const string AbilitiesProperty = "abilities";
    const string GameIdProperty = "gameID";
    const string TypeProperty = "type";
    const string NameProperty = "name";
    const string EventsProperty = "events";
    const string HitTypeProperty = "hitType";
    const string TargetIdProperty = "targetID";
    const string SourceIdProperty = "sourceID";
    const string AbilityGameIdProperty = "abilityGameID";
    const string StartTimeProperty = "startTime";
    const string TimestampProperty = "timestamp";
    const string SourceResourcesProperty = "sourceResources";
    const string HitPointsProperty = "hitPoints";
    const string AmountProperty = "amount";
    const string AbsorbedProperty = "absorbed";
    const string UnmitigatedAmountProperty = "unmitigatedAmount";
    const string MitigatedProperty = "mitigated";
    const string AttackerIdProperty = "attackerID";
    const string ExtraAbilityGameIdProperty = "extraAbilityGameID";
    const string DamageType = "damage";
    const string DeathType = "death";
    const string ResurrectType = "resurrect";
    const string AbsorbedType = "absorbed";
    const string HealType = "heal";
    const int MagicIndex = (int)DamageTakenClass.Magic;
    const int UnmappedAbilitiesListed = 30;

    readonly record struct UnmappedHits(int Hits, double Unmitigated);

    readonly record struct Revival(string Fight, double Seconds);
}

sealed class Tally
{
    static readonly int ClassCount = Enum.GetValues<DamageTakenClass>().Length;

    public readonly double[] Amount = new double[ClassCount], Unmitigated = new double[ClassCount], OtherAbsorbs = new double[ClassCount], Restores = new double[ClassCount];
    public double OwnHeals;
    public readonly List<string> Fights = [];
    public readonly Dictionary<int, LandedHits> Landed = new();
    public readonly Dictionary<int, AvoidedHits> Avoided = new();

    public void Add(DamageTakenClass damageClass, double amount, double unmitigated, double otherAbsorbs, double restore)
    {
        Amount[(int)damageClass] += amount;
        Unmitigated[(int)damageClass] += unmitigated;
        OtherAbsorbs[(int)damageClass] += otherAbsorbs;
        Restores[(int)damageClass] += restore;
    }

    public void Merge(Tally other)
    {
        for (var i = 0; i < ClassCount; i++)
        {
            Amount[i] += other.Amount[i]; Unmitigated[i] += other.Unmitigated[i]; OtherAbsorbs[i] += other.OtherAbsorbs[i]; Restores[i] += other.Restores[i];
        }
        OwnHeals += other.OwnHeals;
    }

    public double[] Shares()
    {
        var gross = Enumerable.Range(0, ClassCount).Sum(i => Amount[i] + OtherAbsorbs[i]);
        var back = OwnHeals + Restores.Sum();
        return [.. Enumerable.Range(0, ClassCount).Select(i =>
        {
            var classGross = Amount[i] + OtherAbsorbs[i];
            return Unmitigated[i] > 0 ? Math.Max(0, (classGross - (gross > 0 ? back * classGross / gross : 0)) / Unmitigated[i]) : 0;
        })];
    }

    public double[] SharesWithRestoresByClass()
    {
        var gross = Enumerable.Range(0, ClassCount).Sum(i => Amount[i] + OtherAbsorbs[i]);
        return [.. Enumerable.Range(0, ClassCount).Select(i =>
        {
            var classGross = Amount[i] + OtherAbsorbs[i];
            return Unmitigated[i] > 0 ? Math.Max(0, (classGross - Restores[i] - (gross > 0 ? OwnHeals * classGross / gross : 0)) / Unmitigated[i]) : 0;
        })];
    }

    public double AllShare() => Unmitigated.Sum() > 0 ? (Amount.Sum() + OtherAbsorbs.Sum() - OwnHeals - Restores.Sum()) / Unmitigated.Sum() : 0;
}
