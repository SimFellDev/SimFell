// Measures the defaults of a training fight's damage pattern (FellowshipSim.Core.Engine.DamagePattern) over the boss
// seconds of the whole-fight files in data/fights (<report>_fight<N>.raw.json, every party member's events).
//
//     dotnet run tools/measure-damage-pattern.cs [-- <fights folder>]
//
// A boss's seconds run from its group's FirstSeenSeconds to its DiesSeconds in the fight's DungeonReader.FromFight
// dungeon, each pull's start rebuilt from the pulls before it (downtime after the in-combat end, or a join's offset) from
// the fight's first enemy contact. Overlapping bosses are one window, and an interval is between two times of one window.
//
// A hit is a damage event of an enemy NPC of the fight on a party member (FightParty). A hit's share is its health loss
// (amount less min(absorbed, amount), WP20) plus the part other players' absorbs took (absorbed events with a caster other than the member, on the same time, member,
// attacker and ability), over the member's max health. Hits of one source instance and ability within 100 ms are one cast.
//
// The output has three definitions of each interval but tank_hit's: the median gap between casts, the mean gap (boss
// seconds over casts), and the rate-matched interval the defaults have (the median amount over the logs' amount a second).
//
// A healer's defaults: tank_hit_interval, the median seconds between the tank's hits of a share of 0.05 or more; tank_hit,
// the tank's net damage a second (its hits' health loss plus other players' absorbs, less its own heals) over its max health ×
// tank_hit_interval; party_pulse and its interval, the median share and seconds between the casts hitting three members or
// more; member_hit and its interval, the same for the casts hitting one or two members other than the tank.
//
// A tank's defaults, over the tank's hits: a hit's kind is its ability's slot of the source's creature (auto_attack for an
// auto attack slot, physical_hit for another physical hit, magic_hit for a magic one); each kind's base amount is the
// median unmitigatedAmount over the DifficultyDamageScale of the fight's difficulty, its interval the median seconds
// between its casts on the tank, and its preset that of most of its hits. An avoided hit (hitType 0, 7 or 8) is no base
// amount, and counts in the kind's rate at the mean of its ability's landed hits in the file.
#:project ../src/FellowshipSim.Engine/FellowshipSim.Engine.csproj
#:property PublishAot=false
using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using FellowshipSim.Core;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Dungeons;
using FellowshipSim.Core.Import;
using FellowshipSim.Engine.Replay;

CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;
CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
string root = Path.GetDirectoryName((string)AppContext.GetData("EntryPointFileDirectoryPath")!)!;
string folder = args.Length > 0 ? args[0] : Path.Combine(root, "data", "fights");
var wholeFight = new Regex(@"^[A-Za-z0-9]+_fight\d+\.raw\.json$");

var tankHitGaps = new Samples();
var pulseShares = new Samples();
var pulseGaps = new Samples();
var memberShares = new Samples();
var memberGaps = new Samples();
double tankNetShare = 0, tankSeconds = 0;
var tankFights = new List<string>();
string[] kinds = ["auto_attack", "physical_hit", "magic_hit"];
var kindAmounts = kinds.ToDictionary(k => k, _ => new Samples());
var kindGaps = kinds.ToDictionary(k => k, _ => new Samples());
var kindPresets = kinds.ToDictionary(k => k, _ => new Dictionary<string, int>());
var noSlot = new Dictionary<string, int>();
var refused = new List<string>();
double maxAnchorError = 0;
var rates = new Rates();

foreach (var path in Directory.GetFiles(folder).Where(p => wholeFight.IsMatch(Path.GetFileName(p))).Order(StringComparer.Ordinal))
{
    string fightName = Path.GetFileName(path).Replace(".raw.json", "");
    byte[] bytes = File.ReadAllBytes(path);
    var party = FightParty.Read(bytes);
    DungeonProfile dungeon;
    JsonDocument summary;
    try
    {
        summary = WholeFight.ToDungeonFight(bytes);
        dungeon = DungeonReader.FromFight(summary.RootElement);
    }
    catch (ArgumentException e)
    {
        refused.Add($"{fightName}: {e.Message}");
        continue;
    }
    using var _summary = summary;
    Dungeons.Of[fightName] = dungeon.Name;
    var head = summary.RootElement.GetProperty("fight");
    double fightStart = head.GetProperty("startTime").GetDouble();
    int difficulty = head.GetProperty("difficultyLevel").GetInt32();
    double damageScale = DifficultyScaling.WithDifficulty(difficulty)!.Damage;
    var creatureOfActor = head.GetProperty("enemyNPCs").EnumerateArray().ToDictionary(n => n.GetProperty("id").GetInt32(), n => n.GetProperty("gameID").GetInt32());

    // The pulls' starts in seconds after the fight's start: pull 1 at the fight's first contact of an enemy with game data.
    double firstContact = summary.RootElement.GetProperty("enemy_contacts").EnumerateArray()
        .Where(c => GameCreatures.ById(creatureOfActor.GetValueOrDefault(c.GetProperty("id").GetInt32())) != null)
        .Min(c => c.GetProperty("first").GetDouble());
    var windows = new List<(double Start, double End)>();
    var starts = new Dictionary<string, double>();
    double inCombatUntil = double.NegativeInfinity;
    DungeonPull? previous = null;
    foreach (var pull in dungeon.Pulls)
    {
        double start = previous == null ? (firstContact - fightStart) / 1000
            : previous.Join is { Pull: var joined, OffsetMs: { } offset } && joined == pull.Name ? starts[previous.Name] + offset / 1000
            : inCombatUntil + pull.DowntimeSeconds;
        starts[pull.Name] = start;
        inCombatUntil = Math.Max(inCombatUntil, start + pull.DurationSeconds);
        foreach (var group in pull.Groups.Where(g => g.Boss)) windows.Add((start + group.FirstSeenSeconds, start + pull.DiesSeconds(group)));
        previous = pull;
    }
    // The boss windows from the log's own contacts and deaths, against the rebuilt ones.
    var bossContacts = summary.RootElement.GetProperty("enemy_contacts").EnumerateArray()
        .Where(c => GameCreatures.ById(creatureOfActor.GetValueOrDefault(c.GetProperty("id").GetInt32())) is { Rank: CreatureRank.Boss })
        .Select(c => (c.GetProperty("first").GetDouble() - fightStart) / 1000).Order().ToList();
    var rebuilt = windows.Select(w => w.Start).Order().ToList();
    for (int i = 0; i < Math.Min(bossContacts.Count, rebuilt.Count); i++) maxAnchorError = Math.Max(maxAnchorError, Math.Abs(bossContacts[i] - rebuilt[i]));
    windows = Merge(windows);
    double bossSeconds = windows.Sum(w => w.End - w.Start);
    int Window(double t)
    {
        double s = (t - fightStart) / 1000;
        for (int i = 0; i < windows.Count; i++) if (s >= windows[i].Start && s <= windows[i].End) return i;
        return -1;
    }

    var members = party.Members.ToDictionary(m => m.ActorId);
    var tanks = party.Members.Where(m => GameHeroData.ByName(m.Hero)?.Role == Role.Tank).ToList();
    int? tank = tanks.Count == 1 ? tanks[0].ActorId : null;

    // The events: damage of an enemy on a member, absorbed parts of those hits, and the tank's own heals.
    var hits = new List<Hit>();
    var othersAbsorbed = new Dictionary<(double, int, int, long), double>();
    double tankOwnHeals = 0;
    using (var document = JsonDocument.Parse(bytes))
    {
        foreach (var e in document.RootElement.GetProperty("events").EnumerateArray())
        {
            string type = e.GetProperty("type").GetString()!;
            double t = e.GetProperty("timestamp").GetDouble();
            int window = Window(t);
            if (window < 0) continue;
            int source = e.TryGetProperty("sourceID", out var s) ? s.GetInt32() : -1;
            int target = e.TryGetProperty("targetID", out var g) ? g.GetInt32() : -1;
            switch (type)
            {
                case "damage" when creatureOfActor.ContainsKey(source) && members.ContainsKey(target):
                    var resources = e.TryGetProperty("targetResources", out var r) ? r : default;
                    double max = resources.ValueKind == JsonValueKind.Object && resources.TryGetProperty("maxHitPoints", out var m) && m.ValueKind == JsonValueKind.Number
                        ? m.GetDouble() : members[target].MaxHealth;
                    hits.Add(new Hit(t, window, source, e.TryGetProperty("sourceInstance", out var si) ? si.GetInt32() : 1, target,
                        e.GetProperty("abilityGameID").GetInt64(), Number(e, "amount"), Number(e, "absorbed"), Number(e, "unmitigatedAmount"), max,
                        e.TryGetProperty("hitType", out var ht) && ht.ValueKind == JsonValueKind.Number ? ht.GetInt32() : 1));
                    break;
                case "absorbed" when members.ContainsKey(target) && source != target && e.TryGetProperty("attackerID", out var a):
                    var key = (t, target, a.GetInt32(), e.TryGetProperty("extraAbilityGameID", out var x) ? x.GetInt64() : 0);
                    othersAbsorbed[key] = othersAbsorbed.GetValueOrDefault(key) + Number(e, "amount");
                    break;
                case "heal" when tank is { } id && source == id && target == id:
                    tankOwnHeals += Number(e, "amount");
                    break;
            }
        }
    }
    // A hit's health loss is its amount less the part of it shields took (WP20: the logged amount has the shield-absorbed
    // part less the pool left; damage driver 0x1450DCF40 takes max(T - A, 0) of health), plus the part other players'
    // absorbs took.
    double Loss(Hit h) => h.Amount - Math.Min(h.Absorbed, h.Amount) + othersAbsorbed.GetValueOrDefault((h.Time, h.Target, h.Source, h.Ability));
    double Share(Hit h) => Loss(h) / h.MaxHealth;
    // An avoided hit (hitType 0, 7 or 8, no unmitigatedAmount) counts in a kind's rate at the mean of its ability's landed hits.
    var landed = hits.Where(h => !h.Avoided).GroupBy(h => h.Ability).ToDictionary(g => g.Key, g => g.Average(h => h.Unmitigated));
    double Raw(Hit h) => h.Avoided ? landed.GetValueOrDefault(h.Ability) : h.Unmitigated;

    // Casts: one source instance's hits of one ability within 100 ms of the hit before.
    var casts = new List<List<Hit>>();
    var open = new Dictionary<(int, int, long), List<Hit>>();
    foreach (var h in hits.OrderBy(h => h.Time))
    {
        var key = (h.Source, h.Instance, h.Ability);
        if (open.TryGetValue(key, out var cast) && h.Time - cast[^1].Time <= 100 && cast[0].Window == h.Window) cast.Add(h);
        else casts.Add(open[key] = [h]);
    }

    // A healer's pattern.
    if (tank is { } tankId)
    {
        var tankHits = hits.Where(h => h.Target == tankId).OrderBy(h => h.Time).ToList();
        Gaps(tankHits.Where(h => Share(h) >= 0.05).Select(h => (h.Window, h.Time)), tankHitGaps, fightName);
        double net = tankHits.Sum(Loss) - tankOwnHeals;
        tankNetShare += net / members[tankId].MaxHealth;
        tankSeconds += bossSeconds;
        tankFights.Add($"{fightName} ({dungeon.Name}) {net / members[tankId].MaxHealth / bossSeconds:F5}/s over {bossSeconds:F0}s");
    }
    var pulses = casts.Where(c => c.Select(h => h.Target).Distinct().Count() >= 3).ToList();
    foreach (var h in pulses.SelectMany(c => c)) if (Share(h) > 0) pulseShares.Add(Share(h), fightName);
    Gaps(pulses.Select(c => (c[0].Window, c[0].Time)), pulseGaps, fightName);
    var single = casts.Where(c => c.Select(h => h.Target).Distinct().Count() is 1 or 2 && c.All(h => h.Target != tank)).ToList();
    foreach (var h in single.SelectMany(c => c)) if (Share(h) > 0) memberShares.Add(Share(h), fightName);
    Gaps(single.Select(c => (c[0].Window, c[0].Time)), memberGaps, fightName);
    // The logs' own rates, beside the medians: each kind's shares a second, a pulse's over the members.
    rates.PulseShare += pulses.SelectMany(c => c).Sum(Share) / party.Members.Count;
    rates.MemberShare += single.SelectMany(c => c).Sum(Share);
    rates.PulseCasts += pulses.Count;
    rates.MemberCasts += single.Count;
    rates.Seconds += bossSeconds;
    if (tank is { } t2)
    {
        rates.TankShare += hits.Where(h => h.Target == t2).Sum(Share);
        rates.TankBigHits += hits.Count(h => h.Target == t2 && Share(h) >= 0.05);
        rates.TankSeconds += bossSeconds;
        foreach (var cast in casts.Where(c => c.Any(h => h.Target == t2)))
        {
            var first = cast.First(h => h.Target == t2);
            var (kind, _) = KindOf(creatureOfActor[first.Source], first.Ability);
            if (kind == null) continue;
            rates.KindCasts[kind] = rates.KindCasts.GetValueOrDefault(kind) + 1;
            rates.KindUnmitigated[kind] = rates.KindUnmitigated.GetValueOrDefault(kind) + cast.Where(h => h.Target == t2).Sum(h => Raw(h) / damageScale);
        }
    }

    // A tank's pattern.
    if (tank is { } onTank)
    {
        var tankCasts = casts.Where(c => c.Any(h => h.Target == onTank)).ToList();
        var byKind = kinds.ToDictionary(k => k, _ => new List<(int, double)>());
        foreach (var cast in tankCasts)
        {
            var first = cast.First(h => h.Target == onTank);
            var (kind, preset) = KindOf(creatureOfActor[first.Source], first.Ability);
            if (kind == null)
            {
                string name = $"ability {first.Ability} of creature {creatureOfActor[first.Source]}";
                noSlot[name] = noSlot.GetValueOrDefault(name) + cast.Count(h => h.Target == onTank);
                continue;
            }
            byKind[kind].Add((first.Window, first.Time));
            foreach (var h in cast.Where(h => h.Target == onTank && !h.Avoided))
            {
                kindAmounts[kind].Add(h.Unmitigated / damageScale, fightName);
                kindPresets[kind][preset ?? "none"] = kindPresets[kind].GetValueOrDefault(preset ?? "none") + 1;
            }
        }
        foreach (var kind in kinds) Gaps(byKind[kind], kindGaps[kind], fightName);
    }
    Console.Error.WriteLine($"{fightName}: {dungeon.Name}, difficulty {difficulty}, {windows.Count} boss windows, {bossSeconds:F0} s, {hits.Count} hits");
}

Console.WriteLine($"Files refused by DungeonReader.FromFight: {refused.Count}");
foreach (var r in refused) Console.WriteLine($"  {r}");
Console.WriteLine($"Most seconds between a boss's rebuilt start and its first contact in the log: {maxAnchorError:F2}");
Console.WriteLine();
Console.WriteLine("A healer's pattern");
double tankHitInterval = tankHitGaps.Median;
Console.WriteLine($"tank_hit_interval = {tankHitInterval:F3} s ({tankHitGaps.Describe()})");
Console.WriteLine($"tank net share a second = {tankNetShare / tankSeconds:F6} over {tankSeconds:F0} boss seconds of {tankFights.Count} fights");
foreach (var f in tankFights) Console.WriteLine($"  {f}");
Console.WriteLine($"tank_hit = {tankNetShare / tankSeconds * tankHitInterval:F5}");
Console.WriteLine($"party_pulse = {pulseShares.Median:F5} ({pulseShares.Describe()})");
Console.WriteLine($"party_pulse_interval = {pulseGaps.Median:F3} s ({pulseGaps.Describe()})");
Console.WriteLine($"member_hit = {memberShares.Median:F5} ({memberShares.Describe()})");
Console.WriteLine($"member_hit_interval = {memberGaps.Median:F3} s ({memberGaps.Describe()})");
Console.WriteLine();
Console.WriteLine("A tank's pattern");
foreach (var kind in kinds)
{
    Console.WriteLine($"{kind} = {kindAmounts[kind].Median:F3} ({kindAmounts[kind].Describe()})");
    Console.WriteLine($"{kind}_interval = {kindGaps[kind].Median:F3} s ({kindGaps[kind].Describe()})");
    Console.WriteLine($"{kind} presets: {string.Join(", ", kindPresets[kind].OrderByDescending(p => p.Value).Select(p => $"{p.Key} {p.Value}"))}");
}
Console.WriteLine();
Console.WriteLine("The logs' rates over the same seconds (each a sum over the boss seconds):");
Console.WriteLine($"tank: {rates.TankShare / rates.TankSeconds:F5} share a second of hits, {rates.TankBigHits / rates.TankSeconds:F4} hits of 0.05 or more a second (mean gap {rates.TankSeconds / rates.TankBigHits:F3} s)");
Console.WriteLine($"party pulse: {rates.PulseShare / rates.Seconds:F5} share a second a member, {rates.PulseCasts / rates.Seconds:F4} casts a second (mean gap {rates.Seconds / rates.PulseCasts:F3} s)");
Console.WriteLine($"member hits: {rates.MemberShare / rates.Seconds:F5} share a second, {rates.MemberCasts / rates.Seconds:F4} casts a second (mean gap {rates.Seconds / rates.MemberCasts:F3} s)");
foreach (var kind in kinds)
{
    Console.WriteLine($"{kind}: {rates.KindUnmitigated.GetValueOrDefault(kind) / rates.TankSeconds:F3} base amount a second, {rates.KindCasts.GetValueOrDefault(kind) / rates.TankSeconds:F4} casts a second (mean gap {rates.TankSeconds / rates.KindCasts.GetValueOrDefault(kind):F3} s)");
}
Console.WriteLine();
Console.WriteLine("The defaults' intervals, rate-matched: the median amount over the logs' rate, so a default pattern has the logs' damage a second");
Console.WriteLine($"party_pulse_interval = {pulseShares.Median / (rates.PulseShare / rates.Seconds):F3} s");
Console.WriteLine($"member_hit_interval = {memberShares.Median / (rates.MemberShare / rates.Seconds):F3} s");
foreach (var kind in kinds)
{
    Console.WriteLine($"{kind}_interval = {kindAmounts[kind].Median / (rates.KindUnmitigated.GetValueOrDefault(kind) / rates.TankSeconds):F3} s");
}
Console.WriteLine();
Console.WriteLine($"Tank hits with no slot of the source's creature: {noSlot.Values.Sum()} hits of {noSlot.Count} abilities");
foreach (var (name, count) in noSlot.OrderByDescending(n => n.Value)) Console.WriteLine($"  {name}: {count}");

// The kind and preset of an enemy's hit, from its creature's slot of the ability; an ID of 1,000,000 and more is an effect.
static (string? Kind, string? Preset) KindOf(int creatureId, long abilityId)
{
    var creature = GameCreatures.ById(creatureId);
    if (creature == null) return (null, null);
    foreach (var slot in creature.Abilities)
    {
        var hit = abilityId >= LogIds.EffectOffset
            ? slot.Hits.FirstOrDefault(h => h.EffectId == abilityId - LogIds.EffectOffset)
            : slot.AbilityId == abilityId ? slot.Hits.FirstOrDefault(h => !h.Healing) : null;
        if (hit == null && !(slot.AbilityId == abilityId && slot.AutoAttack)) continue;
        string? preset = hit?.CalculationPreset;
        if (slot.AutoAttack) return ("auto_attack", preset);
        return (hit?.School == DamageSchool.Magic ? "magic_hit" : "physical_hit", preset);
    }
    return (null, null);
}

static double Number(JsonElement e, string name) => e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetDouble() : 0;

static List<(double Start, double End)> Merge(List<(double Start, double End)> windows)
{
    var merged = new List<(double Start, double End)>();
    foreach (var w in windows.OrderBy(w => w.Start))
    {
        if (merged.Count > 0 && w.Start <= merged[^1].End) merged[^1] = (merged[^1].Start, Math.Max(merged[^1].End, w.End));
        else merged.Add(w);
    }
    return merged;
}

// The seconds between consecutive times of one window.
static void Gaps(IEnumerable<(int Window, double Time)> times, Samples into, string fight)
{
    foreach (var window in times.GroupBy(t => t.Window))
    {
        var sorted = window.Select(t => t.Time).Order().ToList();
        for (int i = 1; i < sorted.Count; i++) into.Add((sorted[i] - sorted[i - 1]) / 1000, fight);
    }
}

readonly record struct Hit(double Time, int Window, int Source, int Instance, int Target, long Ability, double Amount, double Absorbed, double Unmitigated,
    double MaxHealth, int HitType)
{
    public bool Avoided => HitType is 0 or 7 or 8 || Unmitigated <= 0;
}

sealed class Samples
{
    private readonly List<double> _values = [];
    private readonly HashSet<string> _fights = [];

    public void Add(double value, string fight)
    {
        _values.Add(value);
        _fights.Add(fight);
    }

    public double Median
    {
        get
        {
            if (_values.Count == 0) return double.NaN;
            var sorted = _values.Order().ToList();
            return sorted.Count % 2 == 1 ? sorted[sorted.Count / 2] : (sorted[sorted.Count / 2 - 1] + sorted[sorted.Count / 2]) / 2;
        }
    }

    public string Describe() =>
        $"{_values.Count} values, {_fights.Count} fights of {_fights.Select(f => Dungeons.Of[f]).Distinct().Count()} dungeons: {string.Join(", ", _fights.Order(StringComparer.Ordinal))}";
}

sealed class Rates
{
    public double PulseShare, MemberShare, TankShare, Seconds, TankSeconds;
    public int PulseCasts, MemberCasts, TankBigHits;
    public Dictionary<string, int> KindCasts = [];
    public Dictionary<string, double> KindUnmitigated = [];
}

static class Dungeons
{
    public static readonly Dictionary<string, string> Of = [];
}
