#:project ../src/FellowshipSim.Engine/FellowshipSim.Engine.csproj
#:property PublishAot=false
using System.Text.Json;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Import;
using FellowshipSim.Engine.Replay;

string root = Path.GetDirectoryName((string)AppContext.GetData("EntryPointFileDirectoryPath")!)!;
string folder = args.Length > 0 ? args[0] : Path.Combine(root, "data", "fights");
var files = Directory.GetFiles(folder, "*_fight*.raw.json").Where(f => !Path.GetFileName(f).Contains("_p")).Order().ToList();

var classes = new Dictionary<int, DamageTakenClass>();
foreach (var creature in GameCreatures.All)
{
    foreach (var slot in creature.Abilities)
    {
        foreach (var hit in slot.Hits)
        {
            if (hit.Healing) continue;
            var c = DamageTakenShares.ClassOf(hit.School ?? DamageSchool.Physical, hit.Preset?.Flags ?? EffectCalculationFlags.None);
            classes.TryAdd(slot.AbilityId, c);
            classes.TryAdd(LogIds.Effect(hit.EffectId), c);
        }
    }
}

var byHero = new Dictionary<string, Tally>();
var unmapped = new Dictionary<string, (int Hits, double Unmitigated)>();
var revivals = new List<(string Fight, double Seconds)>();
var wipesWithoutResurrect = new List<string>();
int avoidedImputed = 0, avoidedNoLanded = 0;
foreach (string file in files)
{
    var bytes = File.ReadAllBytes(file);
    var party = FightParty.Read(bytes);
    using var doc = JsonDocument.Parse(bytes, new JsonDocumentOptions { MaxDepth = 256 });
    var rootElement = doc.RootElement;
    var fight = rootElement.GetProperty("fight");
    var players = fight.GetProperty("friendlyPlayers").EnumerateArray().Select(p => (int)p.GetDouble()).ToHashSet();
    var types = new Dictionary<int, int>();
    var names = new Dictionary<int, string>();
    foreach (var a in rootElement.GetProperty("master_data").GetProperty("abilities").EnumerateArray())
    {
        int id = (int)a.GetProperty("gameID").GetDouble();
        types[id] = a.TryGetProperty("type", out var t) && int.TryParse(t.ToString(), out int type) ? type : 0;
        names[id] = a.TryGetProperty("name", out var n) ? n.GetString() ?? "" : "";
    }
    var events = rootElement.GetProperty("events");
    string label = Path.GetFileName(file).Replace(".raw.json", "");

    var avoided = new HashSet<int>();
    foreach (var e in events.EnumerateArray())
    {
        if (Str(e, "type") == "damage" && IsAvoided(Int(e, "hitType")) && players.Contains(Int(e, "targetID"))) avoided.Add(Int(e, "abilityGameID"));
    }
    DamageTakenClass ClassOf(int ability)
    {
        if (classes.TryGetValue(ability, out var c)) return c;
        if (types.GetValueOrDefault(ability) == IncomingHitTerms.MagicAbilityType) return DamageTakenClass.Magic;
        return avoided.Contains(ability) ? DamageTakenClass.PhysicalAutoAttack : DamageTakenClass.Physical;
    }

    var tanks = party.Members.Where(m => GameHeroData.ByName(m.Hero)?.Role == Role.Tank).ToDictionary(m => m.ActorId);
    var fightTallies = tanks.ToDictionary(t => t.Key, t => new Tally());
    var alive = party.Members.ToDictionary(m => m.ActorId, _ => true);
    double? wipedAt = null, revivedFrom = null;
    var resurrects = new List<string>();
    double start = fight.GetProperty("startTime").GetDouble();
    foreach (var e in events.EnumerateArray())
    {
        string type = Str(e, "type");
        int source = Int(e, "sourceID"), target = Int(e, "targetID"), ability = Int(e, "abilityGameID");
        double ts = Num(e, "timestamp");
        if (type == "death" && alive.ContainsKey(target))
        {
            alive[target] = false;
            if (alive.Values.All(a => !a)) wipedAt = ts;
        }
        else if (type == "resurrect" && alive.ContainsKey(target))
        {
            if (wipedAt is { } at)
            {
                revivals.Add(($"{label} at {(at - start) / 1000:F1} s", (ts - at) / 1000));
                wipedAt = null;
                revivedFrom = at;
            }
            alive[target] = true;
            if (revivedFrom is { } from)
                resurrects.Add($"{(ts - from) / 1000:F3} s resurrect of {party.Members.First(m => m.ActorId == target).Hero} (source {source}, ability {ability})");
        }
        else if (alive.TryGetValue(source, out bool living) && !living && type != "death"
            && e.TryGetProperty("sourceResources", out var res) && res.TryGetProperty("hitPoints", out var hp) && hp.GetDouble() > 0)
        {
            if (wipedAt is { } at)
            {
                revivals.Add(($"{label} at {(at - start) / 1000:F1} s (first sign of life, {type})", (ts - at) / 1000));
                wipedAt = null;
                revivedFrom = at;
            }
            alive[source] = true;
            if (revivedFrom is { } from)
                resurrects.Add($"{(ts - from) / 1000:F3} s {party.Members.First(m => m.ActorId == source).Hero} alive at a {type} event");
        }
        if (revivedFrom is { } back && alive.Values.All(a => a))
        {
            Console.WriteLine($"{label}: after the wipe at {(back - start) / 1000:F1} s: {string.Join("; ", resurrects)}");
            resurrects.Clear();
            revivedFrom = null;
        }
        if (!fightTallies.TryGetValue(target, out var tally)) continue;
        if (type == "damage" && !players.Contains(source) && source >= 0)
        {
            var c = ClassOf(ability);
            double amount = Num(e, "amount"), absorbed = Num(e, "absorbed");
            if (IsAvoided(Int(e, "hitType")))
            {
                var a = tally.Avoided.GetValueOrDefault(ability);
                tally.Avoided[ability] = (a.Count + 1, c);
                continue;
            }
            double unmitigated = e.TryGetProperty("unmitigatedAmount", out var u) ? u.GetDouble() : amount + Num(e, "mitigated") + absorbed;
            tally.Add(c, amount, unmitigated, 0, Math.Min(absorbed, amount));
            var l = tally.Landed.GetValueOrDefault(ability);
            tally.Landed[ability] = (l.Count + 1, l.Unmitigated + unmitigated);
            if (!classes.ContainsKey(ability))
            {
                string key = $"{ability} {names.GetValueOrDefault(ability)} ({c})";
                var r = unmapped.GetValueOrDefault(key);
                unmapped[key] = (r.Hits + 1, r.Unmitigated + unmitigated);
            }
        }
        else if (type == "absorbed" && source != target && !players.Contains(Int(e, "attackerID")))
            tally.Add(ClassOf(Int(e, "extraAbilityGameID")), 0, 0, Num(e, "amount"), 0);
        else if (type == "heal" && source == target) tally.OwnHeals += Num(e, "amount");
    }
    if (revivedFrom is { } partly) Console.WriteLine($"{label}: resurrects after the wipe at {(partly - start) / 1000:F1} s, not every member: {string.Join("; ", resurrects)}");
    if (wipedAt is { } never) wipesWithoutResurrect.Add($"{label} at {(never - start) / 1000:F1} s");
    foreach (var (id, t) in fightTallies)
    {
        foreach (var (ability, (count, c)) in t.Avoided)
        {
            if (t.Landed.TryGetValue(ability, out var landed) && landed.Count > 0)
            {
                t.Add(c, 0, count * landed.Unmitigated / landed.Count, 0, 0);
                avoidedImputed += count;
            }
            else avoidedNoLanded += count;
        }
        string hero = tanks[id].Hero;
        if (!byHero.TryGetValue(hero, out var all)) byHero[hero] = all = new Tally();
        all.Merge(t);
        all.Fights.Add(label);
        var s = t.Shares();
        Console.WriteLine($"{label} {hero} ({tanks[id].Name}): amount {t.Amount.Sum():F0}, unmitigated {t.Unmitigated.Sum():F0}, other absorbs {t.OtherAbsorbs.Sum():F0}, own heals {t.OwnHeals:F0}, restores {t.Restores.Sum():F0}; shares {s[0]:F4} / {s[1]:F4} / {s[2]:F4}, all {t.AllShare():F4}");
    }
}

Console.WriteLine();
Console.WriteLine("== TankMemberShares (physical auto attack / physical / magic)");
foreach (var (hero, t) in byHero.OrderBy(h => h.Key))
{
    var s = t.Shares();
    var perHit = t.SharesWithRestoresByClass();
    Console.WriteLine($"{hero}: {t.Fights.Count} fights; shares {s[0]:F4} / {s[1]:F4} / {s[2]:F4}; all classes {t.AllShare():F4}");
    Console.WriteLine($"   unmitigated by class {t.Unmitigated[0]:F0} / {t.Unmitigated[1]:F0} / {t.Unmitigated[2]:F0}; amount {t.Amount[0]:F0} / {t.Amount[1]:F0} / {t.Amount[2]:F0}; other absorbs {t.OtherAbsorbs[0]:F0} / {t.OtherAbsorbs[1]:F0} / {t.OtherAbsorbs[2]:F0}");
    Console.WriteLine($"   own heals {t.OwnHeals:F0}; restores by class {t.Restores[0]:F0} / {t.Restores[1]:F0} / {t.Restores[2]:F0}; with each class's own restores {perHit[0]:F4} / {perHit[1]:F4} / {perHit[2]:F4}");
    Console.WriteLine($"   fights: {string.Join(", ", t.Fights)}");
}
Console.WriteLine($"   avoided hits (miss, dodge, parry) with the mean landed raw amount of their ability: {avoidedImputed}; with no landed hit of their ability, left out: {avoidedNoLanded}");
Console.WriteLine();
Console.WriteLine("== Hits of abilities of no creature (the log's rule), by unmitigated");
foreach (var (k, v) in unmapped.OrderByDescending(x => x.Value.Unmitigated).Take(30)) Console.WriteLine($"{v.Unmitigated,14:F0} {v.Hits,6} {k}");
Console.WriteLine($"   all: {unmapped.Values.Sum(v => v.Hits)} hits, unmitigated {unmapped.Values.Sum(v => v.Unmitigated):F0}");
Console.WriteLine();
Console.WriteLine("== PartyRevival: every member dead, then the first resurrect");
if (revivals.Count == 0 && wipesWithoutResurrect.Count == 0) Console.WriteLine($"   no file of the {files.Count} has every member dead at one time");
foreach (var (f, s) in revivals) Console.WriteLine($"{s,8:F3} s  {f}");
foreach (var f in wipesWithoutResurrect) Console.WriteLine($"   no resurrect after: {f}");
return 0;

static string Str(JsonElement e, string p) => e.TryGetProperty(p, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString()! : "";
static double Num(JsonElement e, string p) => e.TryGetProperty(p, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetDouble() : 0;
static bool IsAvoided(int hitType) => hitType is (int)RawHitType.Miss or (int)RawHitType.Dodge or (int)RawHitType.Parry;
static int Int(JsonElement e, string p) => e.TryGetProperty(p, out var v) && v.ValueKind == JsonValueKind.Number ? (int)v.GetDouble() : -1;

sealed class Tally
{
    public readonly double[] Amount = new double[3], Unmitigated = new double[3], OtherAbsorbs = new double[3], Restores = new double[3];
    public double OwnHeals;
    public readonly List<string> Fights = [];
    public readonly Dictionary<int, (int Count, double Unmitigated)> Landed = new();
    public readonly Dictionary<int, (int Count, DamageTakenClass Class)> Avoided = new();

    public void Add(DamageTakenClass c, double amount, double unmitigated, double otherAbsorbs, double restore)
    {
        Amount[(int)c] += amount;
        Unmitigated[(int)c] += unmitigated;
        OtherAbsorbs[(int)c] += otherAbsorbs;
        Restores[(int)c] += restore;
    }

    public void Merge(Tally t)
    {
        for (int i = 0; i < 3; i++)
        {
            Amount[i] += t.Amount[i]; Unmitigated[i] += t.Unmitigated[i]; OtherAbsorbs[i] += t.OtherAbsorbs[i]; Restores[i] += t.Restores[i];
        }
        OwnHeals += t.OwnHeals;
    }

    public double[] Shares()
    {
        double gross = Enumerable.Range(0, 3).Sum(i => Amount[i] + OtherAbsorbs[i]);
        double back = OwnHeals + Restores.Sum();
        return [.. Enumerable.Range(0, 3).Select(i =>
        {
            double g = Amount[i] + OtherAbsorbs[i];
            return Unmitigated[i] > 0 ? Math.Max(0, (g - (gross > 0 ? back * g / gross : 0)) / Unmitigated[i]) : 0;
        })];
    }

    public double[] SharesWithRestoresByClass()
    {
        double gross = Enumerable.Range(0, 3).Sum(i => Amount[i] + OtherAbsorbs[i]);
        return [.. Enumerable.Range(0, 3).Select(i =>
        {
            double g = Amount[i] + OtherAbsorbs[i];
            return Unmitigated[i] > 0 ? Math.Max(0, (g - Restores[i] - (gross > 0 ? OwnHeals * g / gross : 0)) / Unmitigated[i]) : 0;
        })];
    }

    public double AllShare() => Unmitigated.Sum() > 0 ? (Amount.Sum() + OtherAbsorbs.Sum() - OwnHeals - Restores.Sum()) / Unmitigated.Sum() : 0;
}
