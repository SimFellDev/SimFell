using System.Collections.Concurrent;
using System.Text;
using System.Text.Json;
using FellowshipSim.Core.APL;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Dungeons.Affixes;
using FellowshipSim.Core.Engine;
using GrandMelee = FellowshipSim.Core.Heroes.Helena.Abilities.GrandMelee;
using MartialCommand = FellowshipSim.Core.Heroes.Helena.Talents.MartialCommand;
using FellowshipSim.Core.Import;
using FellowshipSim.Engine;
using FellowshipSim.Engine.Replay;
using Xunit.Abstractions;

namespace FellowshipSim.Tests;

/// <summary>
/// Where and why the party dies in a healer hero's sim of a logged dungeon fight, beside the log's same statistics. For
/// each healer's fight: each member's max health, damage a second and healing a second by source (the healer hero, the
/// member itself, other players), absorbs by source, the five-second damage bursts as shares of max health, and each
/// death with its 10 s before: health, damage, healing, absorbs and the healer's casts. HEALER_DEATHS=&lt;hero&gt; or all
/// runs it (HEALER_DEATHS_FIGHTS sim fights, default 100, 4 threads, deaths on and off); the text goes to
/// data/research/tank-healer/healer-sim-deaths/measure-&lt;label&gt;.txt (HEALER_DEATHS_LABEL, default "measure").
/// </summary>
public class HealerDeathMeasureTests(ITestOutputHelper output)
{
    private const int Threads = 4;
    private const double Window = 10.0;
    private const double BurstSeconds = 5.0;

    public static TheoryData<string, string, int> Fights => new()
    {
        { "Sylvie", "xkGbdm8aNDwTcgjF_fight17.raw.json", 4 },
        { "Sylvie", "p8VJDcBdxa7ghqG3_fight124.raw.json", 5 },
        { "Sylvie", "d1LvbCpBWXRM8Hcm_fight14.raw.json", 4 },
        { "Aeona", "Hzc78X3TFPvMVnhb_fight3.raw.json", 32 },
        { "Aeona", "PFtrX9RZJxmv1QfT_fight2.raw.json", 22 },
        { "Aeona", "WcTBrQNX46m9axqP_fight12.raw.json", 68 },
        { "Vigour", "D1fBhVPkwYKXWbpr_fight1.raw.json", 1 },
        { "Vigour", "Prvc4XmbdHBaVRKy_fight12.raw.json", 3 },
        { "Vigour", "7Zmfx9gq6HjvThzc_fight2.raw.json", 5 },
    };

    [Theory]
    [MemberData(nameof(Fights))]
    public void Deaths_Of_A_Healers_Sim_Beside_The_Log(string heroName, string file, int healerId)
    {
        string? which = Environment.GetEnvironmentVariable("HEALER_DEATHS");
        string path = Path.Combine(TestPaths.RepositoryRoot, "data", "fights", file);
        if (which == null || (which != "all" && !which.Split(',').Contains(heroName, StringComparer.OrdinalIgnoreCase) && !which.Split(',').Contains(file))
            || !File.Exists(path))
        {
            output.WriteLine($"HEALER_DEATHS does not name {heroName} or there is no {file}.");
            return;
        }
        int fights = int.TryParse(Environment.GetEnvironmentVariable("HEALER_DEATHS_FIGHTS"), out int n) ? n : 100;
        string label = Environment.GetEnvironmentVariable("HEALER_DEATHS_LABEL") ?? "measure";
        byte[] raw = File.ReadAllBytes(path);
        var log = LogFight.Read(raw, healerId);
        var text = new StringBuilder();
        text.AppendLine($"=== {heroName} {file} (label {label})");
        log.Write(text);
        foreach (bool deaths in new[] { true, false })
        {
            var sim = SimFight.Run(raw, healerId, heroName, log.Name, fights, deaths);
            sim.Write(text, log);
            if (!deaths) WriteAbilities(text, log, sim);
        }
        output.WriteLine(text.ToString());
        string dir = Path.Combine(TestPaths.RepositoryRoot, "data", "research", "tank-healer", "healer-sim-deaths");
        Directory.CreateDirectory(dir);
        lock (FileLock) File.AppendAllText(Path.Combine(dir, $"{label}.txt"), text.ToString());
    }

    private static readonly object FileLock = new();

    /// <summary>
    /// A DPS player's own mitigation and own healing, over every whole-fight file, by hero. For each enemy hit on the player
    /// outside Storm Shield, Martial Command and Grand Melee: the damage before the absorbs (the health loss amount −
    /// min(absorbed, amount), plus absorbed) over the damage-taken formula's (the unmitigated amount × ArmorMultiplier of the
    /// player's combatantinfo Armor for a hit with the Armor flag of its creature slot's preset). Then the player's own heals
    /// and own absorbs over the damage before the absorbs of all its hits. HEALER_DPS_SELF=1 runs it; the text goes to
    /// healer-sim-deaths/dps-self.txt.
    /// </summary>
    [Fact]
    public void A_Dps_Players_Own_Mitigation_And_Healing()
    {
        if (Environment.GetEnvironmentVariable("HEALER_DPS_SELF") != "1") return;
        var flags = new Dictionary<int, EffectCalculationFlags>();
        foreach (var creature in GameCreatures.All)
        {
            foreach (var slot in creature.Abilities)
            {
                foreach (var hit in slot.Hits)
                {
                    if (hit.Healing) continue;
                    var f = hit.Preset?.Flags ?? EffectCalculationFlags.None;
                    flags.TryAdd(slot.AbilityId, f);
                    flags.TryAdd(LogIds.Effect(hit.EffectId), f);
                }
            }
        }
        // Per hero: pre and formula outside the modelled auras, pre of all hits, own heals, own absorbs, hits of no slot.
        var byHero = new Dictionary<string, double[]>();
        var perFight = new List<(string Hero, string Fight, double[] Sums)>();
        foreach (string path in WholeFightFiles.All())
        {
            byte[] raw = File.ReadAllBytes(path);
            var party = FightParty.Read(raw);
            var players = party.Members.Select(m => m.ActorId).ToHashSet();
            var dps = party.Members.Where(m => GameHeroData.ByName(m.Hero)?.Role == Role.Dps).ToDictionary(m => m.ActorId);
            if (dps.Count == 0) continue;
            var active = dps.Keys.ToDictionary(k => k, _ => new HashSet<int>());
            var sums = dps.Keys.ToDictionary(k => k, _ => new double[6]);
            using var doc = JsonDocument.Parse(raw, new JsonDocumentOptions { MaxDepth = 256 });
            foreach (var e in doc.RootElement.GetProperty("events").EnumerateArray())
            {
                string type = e.GetProperty("type").GetString()!;
                int source = e.TryGetProperty("sourceID", out var s) ? s.GetInt32() : -1;
                int target = e.TryGetProperty("targetID", out var t) ? t.GetInt32() : -1;
                if (!dps.TryGetValue(target, out var player)) continue;
                int ability = e.TryGetProperty("abilityGameID", out var a) ? a.GetInt32() : 0;
                double Num(string key) => e.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetDouble() : 0;
                var sum = sums[target];
                switch (type)
                {
                    case "applybuff" or "applybuffstack" or "refreshbuff":
                        active[target].Add(ability);
                        break;
                    case "removebuff":
                        active[target].Remove(ability);
                        break;
                    case "death":
                        active[target].Clear();
                        break;
                    case "heal" when source == target:
                        sum[3] += Num("amount");
                        break;
                    case "absorbed" when source == target:
                        sum[4] += Num("amount");
                        break;
                    case "damage" when !players.Contains(source) && e.TryGetProperty("unmitigatedAmount", out var u) && u.ValueKind == JsonValueKind.Number:
                    {
                        double amount = Num("amount"), absorbed = Num("absorbed");
                        double pre = amount - Math.Min(absorbed, amount) + absorbed;
                        sum[2] += pre;
                        if (!flags.TryGetValue(ability, out var f))
                        {
                            sum[5] += u.GetDouble();
                            break;
                        }
                        if (active[target].Overlaps(ModelledAuras)) break;
                        sum[0] += pre;
                        sum[1] += u.GetDouble() * ((f & EffectCalculationFlags.Armor) != 0 ? DamageTakenFormula.ArmorMultiplier(player.Armor) : 1.0);
                        break;
                    }
                }
            }
            foreach (var (id, sum) in sums)
            {
                string hero = dps[id].Hero;
                if (!byHero.TryGetValue(hero, out var into)) byHero[hero] = into = new double[6];
                for (int i = 0; i < 6; i++) into[i] += sum[i];
                perFight.Add((hero, Path.GetFileName(path).Replace(".raw.json", ""), sum));
            }
        }
        var text = new StringBuilder();
        text.AppendLine($"auras left out: {string.Join(", ", ModelledAuras.Order())}");
        foreach (var (hero, v) in byHero.OrderBy(h => h.Key))
        {
            var fights = perFight.Where(p => p.Hero == hero).ToList();
            text.AppendLine($"{hero}: {fights.Count} players; outside the modelled auras, before absorbs {v[0]:N0} over the formula's {v[1]:N0} = {v[0] / v[1]:F4};"
                + $" own heals {v[3]:N0} and own absorbs {v[4]:N0} over before absorbs {v[2]:N0} = {(v[3] + v[4]) / v[2]:F4}; unmitigated of no slot {v[5]:N0}");
            foreach (var (_, fight, s) in fights)
                text.AppendLine($"  {fight,-28} mitigation {(s[1] > 0 ? s[0] / s[1] : 0):F3}  own {(s[2] > 0 ? (s[3] + s[4]) / s[2] : 0):F3}");
        }
        output.WriteLine(text.ToString());
        string dir = Path.Combine(TestPaths.RepositoryRoot, "data", "research", "tank-healer", "healer-sim-deaths");
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "dps-self.txt"), text.ToString());
    }

    /// <summary>
    /// The stops and the members hit of creature abilities over a dungeon's whole-fight files. HEALER_STOPS names the
    /// abilities by ID (comma separated) and HEALER_STOPS_DUNGEON the dungeon (default Cithrel's Fall). For each ability and
    /// file: begun casts, the casts the tank, the DPS heroes and the healer interrupt (an <c>interrupt</c> naming the ability)
    /// with their median seconds into the cast, the casts stopped with no interrupt (the instance's next <c>begincast</c> or
    /// its death before a <c>cast</c>), and of the completed casts the picked member's hits (the cast's target when it is a
    /// member, else the tank) and the other members' hits, within the ability's cast end plus its channel and 1 s. The text
    /// goes to healer-sim-deaths/stops.txt.
    /// </summary>
    [Fact]
    public void Stops_And_Members_Hit_Of_Creature_Abilities()
    {
        if (Environment.GetEnvironmentVariable("HEALER_STOPS") is not { Length: > 0 } list) return;
        string dungeon = Environment.GetEnvironmentVariable("HEALER_STOPS_DUNGEON") ?? "Cithrel's Fall";
        var abilities = list.Split(',').Select(int.Parse).ToList();
        var slots = abilities.ToDictionary(a => a, a => GameCreatures.All.SelectMany(c => c.Abilities).First(s => s.AbilityId == a));
        var text = new StringBuilder();
        var totals = abilities.ToDictionary(a => a, _ => new long[8]);
        var seconds = abilities.ToDictionary(a => a, _ => new List<double>());
        var ccSeconds = abilities.ToDictionary(a => a, _ => new List<double>());
        foreach (string path in WholeFightFiles.All())
        {
            byte[] raw = File.ReadAllBytes(path);
            using var doc = JsonDocument.Parse(raw, new JsonDocumentOptions { MaxDepth = 256 });
            var root = doc.RootElement;
            var events = root.GetProperty("events");
            string? name = null;
            foreach (var e in events.EnumerateArray())
            {
                if (e.GetProperty("type").GetString() == "dungeonstart") { name = e.TryGetProperty("name", out var n) ? n.GetString() : null; break; }
            }
            if (name != dungeon) continue;
            var party = FightParty.Read(raw);
            var roles = party.Members.ToDictionary(m => m.ActorId, m => GameHeroData.ByName(m.Hero)?.Role ?? Role.Dps);
            int tank = party.Members.FirstOrDefault(m => roles[m.ActorId] == Role.Tank)?.ActorId ?? -1;
            foreach (int ability in abilities)
            {
                var slot = slots[ability];
                var logIds = slot.Hits.Select(h => LogIds.Effect(h.EffectId)).Append(ability).ToHashSet();
                double window = slot.ChannelTime + 1.0;
                // Per instance: the begun cast's time; per completed cast: its time, picked member and members hit.
                var begun = new Dictionary<(int, int), double>();
                var debuffed = new Dictionary<(int, int), double>();
                var casts = new List<(double T, int Picked, HashSet<int> Hit)>();
                long[] c = new long[8]; // begun, tank stops, dps stops, healer stops, other stops, completed, picked hits, other hits
                foreach (var e in events.EnumerateArray())
                {
                    string type = e.GetProperty("type").GetString()!;
                    double t = e.GetProperty("timestamp").GetInt64() / 1000.0;
                    int source = e.TryGetProperty("sourceID", out var s) ? s.GetInt32() : -1;
                    int instance = e.TryGetProperty("sourceInstance", out var si) ? si.GetInt32() : 1;
                    int target = e.TryGetProperty("targetID", out var tg) ? tg.GetInt32() : -1;
                    int id = e.TryGetProperty("abilityGameID", out var a) ? a.GetInt32() : 0;
                    bool fake = e.TryGetProperty("fake", out var f) && f.GetBoolean();
                    switch (type)
                    {
                        case "applydebuff" when roles.ContainsKey(source):
                        {
                            int ti = e.TryGetProperty("targetInstance", out var tii) ? tii.GetInt32() : 1;
                            if (begun.TryGetValue((target, ti), out double at) && !debuffed.ContainsKey((target, ti))) debuffed[(target, ti)] = t - at;
                            break;
                        }
                        case "begincast" when !roles.ContainsKey(source):
                            if (begun.Remove((source, instance)))
                            {
                                c[4]++;
                                // The stop's time: the first debuff of a player's on the instance in the cast.
                                if (debuffed.TryGetValue((source, instance), out double into)) ccSeconds[ability].Add(into);
                            }
                            debuffed.Remove((source, instance));
                            if (id == ability)
                            {
                                begun[(source, instance)] = t;
                                c[0]++;
                            }
                            break;
                        case "cast" when id == ability && !fake && !roles.ContainsKey(source):
                            begun.Remove((source, instance));
                            casts.Add((t, roles.ContainsKey(target) ? target : tank, []));
                            c[5]++;
                            break;
                        case "interrupt" when roles.TryGetValue(source, out var role)
                            && e.TryGetProperty("extraAbilityGameID", out var x) && x.GetInt32() == ability:
                        {
                            int ti = e.TryGetProperty("targetInstance", out var tii) ? tii.GetInt32() : 1;
                            if (!begun.Remove((target, ti), out double at)) break;
                            c[role == Role.Tank ? 1 : role == Role.Dps ? 2 : 3]++;
                            seconds[ability].Add(t - at);
                            break;
                        }
                        case "death" when !roles.ContainsKey(target):
                        {
                            int ti = e.TryGetProperty("targetInstance", out var tii) ? tii.GetInt32() : 1;
                            begun.Remove((target, ti));
                            break;
                        }
                        case "damage" when roles.ContainsKey(target) && logIds.Contains(id):
                            for (int i = casts.Count - 1; i >= 0 && t - casts[i].T <= window; i--)
                            {
                                if (t >= casts[i].T) { casts[i].Hit.Add(target); break; }
                            }
                            break;
                    }
                }
                int others = Math.Max(1, roles.Count - 1);
                foreach (var cast in casts)
                {
                    if (cast.Hit.Contains(cast.Picked)) c[6]++;
                    c[7] += cast.Hit.Count(m => m != cast.Picked);
                }
                text.AppendLine($"{ability} {slot.AbilityName,-22} {Path.GetFileName(path),-36} begun {c[0],4} stops tank {c[1],3} dps {c[2],3} healer {c[3],3} other {c[4],3} completed {c[5],4} picked {c[6],4} others {c[7],4} of {c[5] * others,5}");
                for (int i = 0; i < 8; i++) totals[ability][i] += c[i];
                _otherChances[ability] = _otherChances.GetValueOrDefault(ability) + c[5] * others;
            }
        }
        foreach (int ability in abilities)
        {
            var c = totals[ability];
            var s = seconds[ability].Order().ToList();
            var cc = ccSeconds[ability].Order().ToList();
            text.AppendLine($"   {ability} stops with no interrupt after a player's debuff on the instance: {cc.Count}, median {(cc.Count > 0 ? cc[cc.Count / 2] : 0):F2} s into the cast");
            text.AppendLine($"== {ability} {slots[ability].AbilityName}: begun {c[0]}, stops tank {c[1]} dps {c[2]} ({(c[0] > 0 ? c[2] / (double)c[0] : 0):F3} of begun) healer {c[3]} other {c[4]} ({(c[0] > 0 ? c[4] / (double)c[0] : 0):F3}),"
                + $" median {(s.Count > 0 ? s[s.Count / 2] : 0):F2} s; completed {c[5]}, picked {c[6]} ({(c[5] > 0 ? c[6] / (double)c[5] : 0):F3}), others {c[7]} of {_otherChances.GetValueOrDefault(ability)} ({(_otherChances.GetValueOrDefault(ability) > 0 ? c[7] / (double)_otherChances[ability] : 0):F3})");
        }
        output.WriteLine(text.ToString());
        string dir = Path.Combine(TestPaths.RepositoryRoot, "data", "research", "tank-healer", "healer-sim-deaths");
        Directory.CreateDirectory(dir);
        File.AppendAllText(Path.Combine(dir, "stops.txt"), text.ToString());
    }

    private readonly Dictionary<int, long> _otherChances = [];

    // The enemies' unmitigated damage a second on the members other than the tank, by ability: the log's against the sim's
    // with no deaths (its first 100 fights' series), each a second of the member's fight.
    private static void WriteAbilities(StringBuilder text, LogFight log, SimFight sim)
    {
        var logBy = log.Members.Where(m => m.Role != Role.Tank).SelectMany(m => m.Hits)
            .GroupBy(h => h.Ability).ToDictionary(g => g.Key, g => g.Sum(h => h.Unmitigated) / log.Seconds);
        var series = sim.Owners.Where(o => o.Member.Role != Role.Tank).Select(o => o.Member).ToList();
        int fights = Math.Min(100, sim.Fights);
        var simBy = series.SelectMany(m => m.Hits).GroupBy(h => h.Ability)
            .ToDictionary(g => g.Key, g => g.Sum(h => h.Unmitigated) / (sim.Seconds * fights));
        text.AppendLine("  the non-tank members' unmitigated a second by ability, log against sim with no deaths:");
        foreach (string ability in logBy.Keys.Union(simBy.Keys).OrderByDescending(a => Math.Max(logBy.GetValueOrDefault(a), simBy.GetValueOrDefault(a))).Take(20))
        {
            double l = logBy.GetValueOrDefault(ability), s = simBy.GetValueOrDefault(ability);
            text.AppendLine($"    {ability,-34} log {l,8:F0} sim {s,8:F0} ratio {(l > 0 ? s / l : 0),6:F2}");
        }
        text.AppendLine("  the absorbs on each role a second by absorb, log against sim with no deaths:");
        foreach (var role in new[] { Role.Tank, Role.Healer, Role.Dps })
        {
            var logAbs = log.Members.Where(m => m.Role == role).SelectMany(m => m.AbsorbByName).GroupBy(x => x.Key).ToDictionary(g => g.Key, g => g.Sum(x => x.Value) / log.Seconds);
            var simAbs = sim.Members.Where(m => m.Role == role).SelectMany(m => m.AbsorbByName).GroupBy(x => x.Key).ToDictionary(g => g.Key, g => g.Sum(x => x.Value) / (sim.Seconds * sim.Fights));
            foreach (string name in logAbs.Keys.Union(simAbs.Keys).OrderByDescending(n => Math.Max(logAbs.GetValueOrDefault(n), simAbs.GetValueOrDefault(n))).Take(6))
                text.AppendLine($"    {role,-6} {name,-34} log {logAbs.GetValueOrDefault(name),8:F0} sim {simAbs.GetValueOrDefault(name),8:F0}");
        }
    }

    // Storm Shield, Martial Command and Grand Melee: the auras a party member's damage taken has from other sources.
    // With them, every aura of the replay's party buffs and every aura of a healer hero's classes (its abilities, talents and
    // legendaries) that changes the damage a member takes: the sim's healer puts those on a member itself.
    private static readonly HashSet<int> ModelledAuras = DamageTakenAuras();

    private static HashSet<int> DamageTakenAuras()
    {
        StatType[] stats = [StatType.IncomingDamageMultiplier, StatType.PhysicalIncomingDamageMultiplier, StatType.MagicalIncomingDamageMultiplier,
            StatType.PhysicalDamageReduction, StatType.MagicDamageReduction, StatType.AoeIncomingDamageMultiplier, StatType.DamageMitigationScale];
        bool Changes(AuraDef aura) => aura.LogId > 0 && aura.Modifiers.Any(m => stats.Contains(m.Type));
        var healers = GameHeroData.Heroes.Where(h => h.Role == Role.Healer).Select(h => h.Name).ToHashSet();
        var auras = new HashSet<int> { LogIdOf(StormShield.Shield), LogIdOf(MartialCommand.PartyBuff), LogIdOf(GrandMelee.FriendlyAura) };
        foreach (var buff in PartyBuffs.All) if (Changes(buff.Aura)) auras.Add(LogIdOf(buff.Aura));
        foreach (var type in typeof(Hero).Assembly.GetTypes())
        {
            bool healerClass = type.Namespace is { } ns && healers.Any(h => ns.StartsWith($"FellowshipSim.Core.Heroes.{h}"));
            bool legendary = type.Namespace == "FellowshipSim.Core.Customization.Legendaries";
            if (!healerClass && !legendary) continue;
            foreach (var field in type.GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static))
            {
                if (field.FieldType == typeof(AuraDef) && field.GetValue(null) is AuraDef aura && Changes(aura)) auras.Add(LogIdOf(aura));
            }
        }
        return auras;
    }

    private static int LogIdOf(AuraDef aura) => aura.LogId;

    /// <summary>
    /// The tank's auras on the other players at the enemies' hits, over every whole-fight file: for each tank hero, each
    /// aura the tank gives another player on 1% or more of those players' unmitigated damage, its share, by fight.
    /// HEALER_TANK_AURAS=1 runs it; the text goes to healer-sim-deaths/tank-auras.txt.
    /// </summary>
    [Fact]
    public void A_Tanks_Auras_On_The_Other_Players()
    {
        if (Environment.GetEnvironmentVariable("HEALER_TANK_AURAS") != "1") return;
        // Per tank hero: allies' unmitigated, and per aura the part under it; per fight the same.
        var total = new Dictionary<string, double>();
        var under = new Dictionary<(string Hero, int Aura), double>();
        var fights = new Dictionary<string, List<string>>();
        var names = new Dictionary<int, string>();
        var perFight = new List<(string Hero, string Fight, double Total, Dictionary<int, double> Under)>();
        foreach (string path in WholeFightFiles.All())
        {
            byte[] raw = File.ReadAllBytes(path);
            var party = FightParty.Read(raw);
            var tank = party.Members.FirstOrDefault(m => GameHeroData.ByName(m.Hero)?.Role == Role.Tank);
            if (tank == null) continue;
            var allies = party.Members.Where(m => m != tank).Select(m => m.ActorId).ToHashSet();
            var players = party.Members.Select(m => m.ActorId).ToHashSet();
            var active = allies.ToDictionary(a => a, _ => new HashSet<int>());
            double fightTotal = 0;
            var fightUnder = new Dictionary<int, double>();
            using var doc = JsonDocument.Parse(raw, new JsonDocumentOptions { MaxDepth = 256 });
            var root = doc.RootElement;
            foreach (var a in root.GetProperty("master_data").GetProperty("abilities").EnumerateArray())
                names.TryAdd(a.GetProperty("gameID").GetInt32(), a.GetProperty("name").GetString() ?? "");
            foreach (var e in root.GetProperty("events").EnumerateArray())
            {
                string type = e.GetProperty("type").GetString()!;
                int source = e.TryGetProperty("sourceID", out var s) ? s.GetInt32() : -1;
                int target = e.TryGetProperty("targetID", out var t) ? t.GetInt32() : -1;
                if (!active.TryGetValue(target, out var auras)) continue;
                int ability = e.TryGetProperty("abilityGameID", out var ab) ? ab.GetInt32() : 0;
                switch (type)
                {
                    case "applybuff" or "applybuffstack" or "refreshbuff" when source == tank.ActorId:
                        auras.Add(ability);
                        break;
                    case "removebuff" when source == tank.ActorId:
                        auras.Remove(ability);
                        break;
                    case "death":
                        auras.Clear();
                        break;
                    case "damage" when !players.Contains(source) && e.TryGetProperty("unmitigatedAmount", out var u) && u.ValueKind == JsonValueKind.Number:
                        fightTotal += u.GetDouble();
                        foreach (int aura in auras) fightUnder[aura] = fightUnder.GetValueOrDefault(aura) + u.GetDouble();
                        break;
                }
            }
            total[tank.Hero] = total.GetValueOrDefault(tank.Hero) + fightTotal;
            foreach (var (aura, v) in fightUnder) under[(tank.Hero, aura)] = under.GetValueOrDefault((tank.Hero, aura)) + v;
            perFight.Add((tank.Hero, Path.GetFileName(path).Replace(".raw.json", ""), fightTotal, fightUnder));
        }
        var text = new StringBuilder();
        foreach (var (hero, sum) in total.OrderBy(t => t.Key))
        {
            int count = perFight.Count(f => f.Hero == hero);
            text.AppendLine($"{hero}: {count} fights, the allies' unmitigated {sum:N0}");
            foreach (var ((h, aura), v) in under.Where(x => x.Key.Hero == hero && x.Value >= 0.01 * sum).OrderByDescending(x => x.Value))
            {
                text.AppendLine($"  aura {aura} {names.GetValueOrDefault(aura),-30} {v / sum:F4} of the allies' unmitigated");
                foreach (var f in perFight.Where(f => f.Hero == hero))
                    text.AppendLine($"    {f.Fight,-28} {(f.Total > 0 ? f.Under.GetValueOrDefault(aura) / f.Total : 0):F3}");
            }
        }
        output.WriteLine(text.ToString());
        string dir = Path.Combine(TestPaths.RepositoryRoot, "data", "research", "tank-healer", "healer-sim-deaths");
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "tank-auras.txt"), text.ToString());
    }

    /// <summary>
    /// The auras on each member at the enemies' hits of a healer's fight: for each aura on 2% or more of a role's
    /// unmitigated damage, its share, and the damage before the absorbs over the unmitigated amount under it and without it.
    /// The amount before the absorbs is the health loss (amount − min(absorbed, amount)) + absorbed. HEALER_AURAS=1 runs it; the text goes to healer-sim-deaths/auras.txt.
    /// </summary>
    [Theory]
    [MemberData(nameof(Fights))]
    public void Auras_On_The_Members_At_The_Enemies_Hits(string heroName, string file, int healerId)
    {
        string path = Path.Combine(TestPaths.RepositoryRoot, "data", "fights", file);
        if (Environment.GetEnvironmentVariable("HEALER_AURAS") != "1" || !File.Exists(path)) return;
        byte[] raw = File.ReadAllBytes(path);
        var party = FightParty.Read(raw);
        var roles = party.Members.ToDictionary(m => m.ActorId, m => m.ActorId == healerId ? "healer" : GameHeroData.ByName(m.Hero)?.Role == Role.Tank ? "tank" : "dps");
        var heroes = party.Members.ToDictionary(m => m.ActorId, m => m.Hero);
        using var doc = JsonDocument.Parse(raw, new JsonDocumentOptions { MaxDepth = 256 });
        var root = doc.RootElement;
        var abilities = root.GetProperty("master_data").GetProperty("abilities").EnumerateArray()
            .GroupBy(a => a.GetProperty("gameID").GetInt32()).ToDictionary(g => g.Key, g => (Name: g.First().GetProperty("name").GetString() ?? "", Type: g.First().GetProperty("type").GetString() ?? ""));
        var active = roles.Keys.ToDictionary(k => k, _ => new HashSet<int>());
        // Per role: unmitigated and before-absorb sums overall, by school type, and under each aura.
        var total = new Dictionary<string, (double U, double P)>();
        var byType = new Dictionary<(string Role, string Type), (double U, double P)>();
        var under = new Dictionary<(string Role, int Aura), (double U, double P)>();
        var byHeroRole = new Dictionary<(string Role, string Hero), (double U, double P)>();
        foreach (var e in root.GetProperty("events").EnumerateArray())
        {
            string type = e.GetProperty("type").GetString()!;
            int source = e.TryGetProperty("sourceID", out var s) ? s.GetInt32() : -1;
            int target = e.TryGetProperty("targetID", out var t) ? t.GetInt32() : -1;
            if (!roles.TryGetValue(target, out string? role)) continue;
            int ability = e.TryGetProperty("abilityGameID", out var a) ? a.GetInt32() : 0;
            switch (type)
            {
                case "applybuff" or "applydebuff" or "applybuffstack" or "refreshbuff":
                    active[target].Add(ability);
                    break;
                case "removebuff" or "removedebuff":
                    active[target].Remove(ability);
                    break;
                case "death":
                    active[target].Clear();
                    break;
                case "damage" when !roles.ContainsKey(source):
                {
                    if (!e.TryGetProperty("unmitigatedAmount", out var u) || u.ValueKind != JsonValueKind.Number) break;
                    double unmit = u.GetDouble();
                    double amount = e.TryGetProperty("amount", out var am) ? am.GetDouble() : 0;
                    double absorbed = e.TryGetProperty("absorbed", out var ab) ? ab.GetDouble() : 0;
                    // The health loss (WP20) and the absorbed part.
                    double pre = amount - Math.Min(absorbed, amount) + absorbed;
                    void Add<TKey>(Dictionary<TKey, (double U, double P)> d, TKey key) where TKey : notnull
                    {
                        var v = d.GetValueOrDefault(key);
                        d[key] = (v.U + unmit, v.P + pre);
                    }
                    Add(total, role);
                    Add(byType, (role, abilities.GetValueOrDefault(ability).Type ?? "?"));
                    // A hit no absorb took: its amount is the damage after mitigation, with no reading of the absorbs.
                    if (absorbed == 0)
                    {
                        Add(byType, (role + " no absorb", abilities.GetValueOrDefault(ability).Type ?? "?"));
                        Add(total, role + " no absorb");
                        if (!active[target].Overlaps(ModelledAuras)) Add(total, role + " no absorb, no modelled aura");
                    }
                    Add(byHeroRole, (role, heroes[target]));
                    foreach (int aura in active[target]) Add(under, (role, aura));
                    break;
                }
            }
        }
        var text = new StringBuilder();
        text.AppendLine($"=== {heroName} {file}");
        foreach (var (role, (U, P)) in total.OrderBy(x => x.Key))
        {
            text.AppendLine($"  {role}: before absorbs / unmitigated {P / U:F3} over {U:N0}");
            foreach (var ((r, hero), v) in byHeroRole.Where(x => x.Key.Role == role)) text.AppendLine($"    hero {hero,-10} {v.P / v.U:F3} over {v.U:N0}");
            foreach (var ((r, school), v) in byType.Where(x => x.Key.Role == role).OrderByDescending(x => x.Value.U))
                text.AppendLine($"    type {school,-4} {v.U / U:P1} of the unmitigated, ratio {v.P / v.U:F3}");
            foreach (var ((r, aura), v) in under.Where(x => x.Key.Role == role && x.Value.U >= 0.02 * U).OrderByDescending(x => x.Value.U))
            {
                double outU = U - v.U, outP = P - v.P;
                text.AppendLine($"    aura {aura,8} {abilities.GetValueOrDefault(aura).Name,-34} {v.U / U,7:P1} under: {v.P / v.U:F3} without: {(outU > 0 ? outP / outU : 0):F3}");
            }
        }
        output.WriteLine(text.ToString());
        string dir = Path.Combine(TestPaths.RepositoryRoot, "data", "research", "tank-healer", "healer-sim-deaths");
        Directory.CreateDirectory(dir);
        lock (FileLock) File.AppendAllText(Path.Combine(dir, "auras.txt"), text.ToString());
    }

    /// <summary>The healing source of a heal or an absorb on a member.</summary>
    private enum Source { Healer, Self, Other }

    /// <summary>One member's side of a fight: its totals and its time series.</summary>
    private sealed class Member(string name, Role role, string hero, bool isHealer)
    {
        public readonly string Name = name;
        public readonly Role Role = role;
        public readonly string Hero = hero;
        public readonly bool IsHealer = isHealer;
        public double MaxHealth;
        public double Unmitigated, Loss;
        public readonly double[] Heal = new double[3], Overheal = new double[3], Absorb = new double[3];
        public readonly List<(double T, double Loss, double Unmitigated, string Ability)> Hits = [];
        public readonly List<(double T, double Amount, Source Source)> Heals = [];
        public readonly List<(double T, double Amount, Source Source)> Absorbs = [];
        public readonly Dictionary<string, double> AbsorbByName = [];
        public readonly List<(double T, double Health)> Samples = [];
        public readonly List<Death> Deaths = [];
        public double DeadSeconds;
    }

    private sealed record Death(double T, string Ability, string Enemies, string Casting);

    private static Source SourceOf(int source, int target, int healer) =>
        source == healer ? Source.Healer : source == target ? Source.Self : Source.Other;

    private static double HealthAt(Member m, double t)
    {
        double health = m.MaxHealth;
        foreach (var (time, h) in m.Samples)
        {
            if (time > t) break;
            health = h;
        }
        return health;
    }

    // The window's statistics of one death, each a share of the member's max health.
    private static (double Loss, double Healer, double Self, double Other, double Absorbed, double H10, double H5, double H2) WindowOf(Member m, double t)
    {
        double from = t - Window;
        double loss = m.Hits.Where(h => h.T > from && h.T <= t).Sum(h => h.Loss);
        double[] heal = new double[3];
        foreach (var h in m.Heals.Where(h => h.T > from && h.T <= t)) heal[(int)h.Source] += h.Amount;
        double absorbed = m.Absorbs.Where(a => a.T > from && a.T <= t).Sum(a => a.Amount);
        double max = Math.Max(1, m.MaxHealth);
        return (loss / max, heal[0] / max, heal[1] / max, heal[2] / max, absorbed / max,
            HealthAt(m, from) / max, HealthAt(m, t - 5) / max, HealthAt(m, t - 2) / max);
    }

    // The five-second losses of a member at each second it was alive, as shares of max health: 90th and 99th percentile,
    // and the share above 0.5 and above 1.
    private static (double P90, double P99, double Over50, double Over100) Bursts(IEnumerable<Member> members, double seconds)
    {
        var all = new List<double>();
        foreach (var m in members)
        {
            int length = (int)Math.Ceiling(seconds) + 1;
            var perSecond = new double[length];
            foreach (var h in m.Hits)
            {
                int i = (int)h.T;
                if (i >= 0 && i < length) perSecond[i] += h.Loss;
            }
            double rolling = 0;
            for (int i = 0; i < length; i++)
            {
                rolling += perSecond[i];
                if (i >= BurstSeconds) rolling -= perSecond[i - (int)BurstSeconds];
                if (rolling > 0) all.Add(rolling / Math.Max(1, m.MaxHealth));
            }
        }
        if (all.Count == 0) return (0, 0, 0, 0);
        all.Sort();
        return (all[(int)(0.9 * (all.Count - 1))], all[(int)(0.99 * (all.Count - 1))], all.Count(v => v > 0.5) / (double)all.Count,
            all.Count(v => v > 1) / (double)all.Count);
    }

    private static void WriteMembers(StringBuilder text, IReadOnlyList<Member> members, double seconds, int fights)
    {
        double s = seconds * fights;
        text.AppendLine($"  {"member",-14} {"role",-6} {"hero",-8} {"max hp",8} {"unmit/s",9} {"loss/s",8} {"heal:healer",11} {"self",7} {"other",7} {"abs:healer",10} {"self",7} {"other",7} {"overheal hlr",12} {"deaths",7} {"dead s",7}");
        foreach (var m in members)
        {
            text.AppendLine($"  {m.Name,-14} {m.Role,-6} {m.Hero,-8} {m.MaxHealth,8:F0} {m.Unmitigated / s,9:F0} {m.Loss / s,8:F0} {m.Heal[0] / s,11:F0} {m.Heal[1] / s,7:F0} {m.Heal[2] / s,7:F0} {m.Absorb[0] / s,10:F0} {m.Absorb[1] / s,7:F0} {m.Absorb[2] / s,7:F0} {m.Overheal[0] / s,12:F0} {m.Deaths.Count / (double)fights,7:F2} {m.DeadSeconds / fights,7:F0}");
        }
        foreach (var role in new[] { Role.Tank, Role.Healer, Role.Dps })
        {
            var b = Bursts(members.Where(m => m.Role == role), seconds);
            text.AppendLine($"  5 s loss / max health, {role,-6}: p90 {b.P90:F3} p99 {b.P99:F3} over 0.5 {b.Over50:P2} over 1 {b.Over100:P2}");
        }
    }

    private static void WriteDeaths(StringBuilder text, IReadOnlyList<Member> members, int fights, Func<Member, double, string> healerCasts, int detail,
        Func<Member, bool> detailOf)
    {
        var rows = members.SelectMany(m => m.Deaths.Select(d => (m, d, w: WindowOf(m, d.T)))).ToList();
        foreach (var role in new[] { Role.Tank, Role.Healer, Role.Dps })
        {
            var r = rows.Where(x => x.m.Role == role).ToList();
            if (r.Count == 0) continue;
            text.AppendLine($"  deaths of {role,-6} {r.Count / (double)fights,7:F2} a fight; 10 s before (share of max hp): loss {r.Average(x => x.w.Loss):F2}"
                + $" heal healer {r.Average(x => x.w.Healer):F2} self {r.Average(x => x.w.Self):F2} other {r.Average(x => x.w.Other):F2} absorbed {r.Average(x => x.w.Absorbed):F2}"
                + $" health at -10 s {r.Average(x => x.w.H10):F2} -5 s {r.Average(x => x.w.H5):F2} -2 s {r.Average(x => x.w.H2):F2}");
        }
        foreach (var g in rows.GroupBy(x => x.d.Ability).OrderByDescending(g => g.Count()).Take(8))
            text.AppendLine($"    killing ability {g.Key,-34} {g.Count() / (double)fights,7:F2} a fight");
        var times = rows.Select(x => x.d.T).OrderBy(t => t).ToList();
        if (times.Count > 0)
        {
            text.AppendLine($"    death times: first quartile {times[times.Count / 4]:F0} s, median {times[times.Count / 2]:F0} s");
        }
        foreach (var (m, d, w) in rows.Where(x => detailOf(x.m)).OrderBy(x => x.m.Name).ThenBy(x => x.d.T).Take(detail))
        {
            text.AppendLine($"    {d.T,8:F1} s {m.Name,-12} {m.Role,-6} by {d.Ability,-28} loss {w.Loss:F2} heal {w.Healer:F2}/{w.Self:F2}/{w.Other:F2} abs {w.Absorbed:F2}"
                + $" health {w.H10:F2} {w.H5:F2} {w.H2:F2} | {d.Enemies} | healer: {healerCasts(m, d.T)} {d.Casting}");
        }
    }

    /// <summary>The log's side of a fight.</summary>
    private sealed class LogFight
    {
        public string Name = "";
        public double Seconds;
        public List<Member> Members = [];
        public List<(double T, string Ability)> HealerCasts = [];
        public int Resurrects;

        public static LogFight Read(byte[] raw, int healerId)
        {
            var fight = new LogFight();
            var party = FightParty.Read(raw);
            using var doc = JsonDocument.Parse(raw, new JsonDocumentOptions { MaxDepth = 256 });
            var root = doc.RootElement;
            var f = root.GetProperty("fight");
            long start = f.GetProperty("startTime").GetInt64();
            fight.Seconds = (f.GetProperty("endTime").GetInt64() - start) / 1000.0;
            var abilities = root.GetProperty("master_data").GetProperty("abilities").EnumerateArray()
                .GroupBy(a => a.GetProperty("gameID").GetInt32()).ToDictionary(g => g.Key, g => g.First().GetProperty("name").GetString() ?? "");
            var names = root.GetProperty("master_data").GetProperty("actors").EnumerateArray()
                .GroupBy(a => a.GetProperty("id").GetInt32()).ToDictionary(g => g.Key, g => g.First().GetProperty("name").GetString() ?? "");
            var byId = new Dictionary<int, Member>();
            foreach (var p in party.Members)
            {
                var record = GameHeroData.ByName(p.Hero);
                var m = new Member(p.Name, record?.Role ?? Role.Dps, p.Hero, p.ActorId == healerId) { MaxHealth = p.MaxHealth };
                byId[p.ActorId] = m;
                fight.Members.Add(m);
            }
            fight.Name = byId[healerId].Name;
            var maxes = byId.Keys.ToDictionary(k => k, _ => new List<double>());
            var deadSince = new Dictionary<int, double>();
            var recent = byId.Keys.ToDictionary(k => k, _ => new List<(double T, string Enemy)>());
            foreach (var e in root.GetProperty("events").EnumerateArray())
            {
                string type = e.GetProperty("type").GetString()!;
                double t = (e.GetProperty("timestamp").GetInt64() - start) / 1000.0;
                int source = e.TryGetProperty("sourceID", out var s) ? s.GetInt32() : -1;
                int target = e.TryGetProperty("targetID", out var tg) ? tg.GetInt32() : -1;
                double Num(string key) => e.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetDouble() : 0;
                string Ability() => abilities.GetValueOrDefault(e.TryGetProperty("abilityGameID", out var a) ? a.GetInt32() : 0, "?");
                // A dead member is back at its next event as a source.
                if (byId.ContainsKey(source) && type is "cast" or "damage" or "heal" or "begincast" && deadSince.Remove(source, out double since))
                    byId[source].DeadSeconds += t - since;
                if (byId.TryGetValue(target, out var member) && e.TryGetProperty("targetResources", out var tr) && tr.ValueKind == JsonValueKind.Object
                    && tr.TryGetProperty("hitPoints", out var hp) && type != "death")
                {
                    member.Samples.Add((t, hp.GetDouble()));
                    if (tr.TryGetProperty("maxHitPoints", out var mhp)) maxes[target].Add(mhp.GetDouble());
                }
                switch (type)
                {
                    case "damage" when member != null && !byId.ContainsKey(source):
                    {
                        double amount = Num("amount"), absorbed = Num("absorbed");
                        double loss = Math.Max(amount - absorbed, 0);
                        member.Unmitigated += Num("unmitigatedAmount");
                        member.Loss += loss;
                        member.Hits.Add((t, loss, Num("unmitigatedAmount"), Ability()));
                        recent[target].Add((t, names.GetValueOrDefault(source, "?")));
                        break;
                    }
                    case "heal" when member != null && byId.ContainsKey(source):
                    {
                        var src = SourceOf(source, target, healerId);
                        member.Heal[(int)src] += Num("amount");
                        member.Overheal[(int)src] += Num("overheal");
                        member.Heals.Add((t, Num("amount"), src));
                        break;
                    }
                    case "absorbed" when member != null && byId.ContainsKey(source):
                    {
                        var src = SourceOf(source, target, healerId);
                        member.Absorb[(int)src] += Num("amount");
                        member.Absorbs.Add((t, Num("amount"), src));
                        string absorbName = src == Source.Healer ? Ability() : $"{Ability()} ({src})";
                        member.AbsorbByName[absorbName] = member.AbsorbByName.GetValueOrDefault(absorbName) + Num("amount");
                        break;
                    }
                    case "death" when member != null:
                    {
                        var enemies = string.Join(", ", recent[target].Where(r => r.T > t - Window).GroupBy(r => r.Enemy).OrderByDescending(g => g.Count()).Take(3).Select(g => g.Key));
                        member.Deaths.Add(new Death(t, Ability(), enemies, ""));
                        member.Samples.Add((t, 0));
                        deadSince[target] = t;
                        break;
                    }
                    case "resurrect" when member != null:
                        fight.Resurrects++;
                        break;
                    case "cast" when source == healerId && !(e.TryGetProperty("fake", out var fk) && fk.GetBoolean()):
                        fight.HealerCasts.Add((t, Ability()));
                        break;
                }
            }
            foreach (var (id, since) in deadSince) byId[id].DeadSeconds += fight.Seconds - since;
            foreach (var (id, list) in maxes)
            {
                if (list.Count == 0) continue;
                list.Sort();
                byId[id].MaxHealth = list[list.Count / 2];
            }
            return fight;
        }

        public void Write(StringBuilder text)
        {
            text.AppendLine($"log: {Seconds:F0} s, deaths {Members.Sum(m => m.Deaths.Count)}, resurrects {Resurrects}");
            WriteMembers(text, Members, Seconds, 1);
            WriteDeaths(text, Members, 1, (_, t) => Casts(HealerCasts, t), 50, _ => true);
        }
    }

    private static string Casts(IEnumerable<(double T, string Ability)> casts, double t) =>
        string.Join(" ", casts.Where(c => c.T > t - Window && c.T <= t).GroupBy(c => c.Ability).Select(g => $"{g.Key}×{g.Count()}"));

    /// <summary>The sim's side of a fight: every sim fight's members, over the run.</summary>
    private sealed class SimFight
    {
        public bool DeathsOn;
        public int Fights;
        public double Seconds;
        public double Hps, RawHps, Dps;
        public int Wipes;
        public List<Member> Members = [];
        public readonly List<(Member Member, List<(double T, string Ability)> Casts)> Owners = [];

        public static SimFight Run(byte[] raw, int healerId, string heroName, string logName, int fights, bool deaths)
        {
            var combatant = CombatantOf(raw, healerId);
            var build = CharacterReader.FromCombatantInfo(combatant, logName, heroName);
            string actions = DefaultActionLists.Read(heroName, DefaultActionLists.DefaultName)!;
            var settings = new SimSettings(fights, 0, DegreeOfParallelism: Threads, IncomingDamage: true, Deaths: deaths);
            var profile = SimProfile.FromFight(new SimcProfile(build, actions), settings, raw, healerId);
            var all = new ConcurrentBag<(List<Member> Members, List<(double T, string Ability)> Casts, int[] Wipes)>();
            var sim = new MonteCarloSimulator(() =>
            {
                var hero = HeroImporter.Import(build);
                // The hero is the worker's for every fight: its casts go to the fight in progress.
                List<(double, string)>? current = null;
                hero.OnCastCompleted += (ability, _, at) => current?.Add((at.TotalSeconds, ability.Name));
                var members = new Dictionary<PartyMember, Member>();
                hero.OnAbsorbed += (absorb, pm, amount, _) =>
                {
                    if (!members.TryGetValue(pm, out var m)) return;
                    string name = absorb.Ability?.Name ?? $"effect {absorb.EffectId}";
                    m.AbsorbByName[name] = m.AbsorbByName.GetValueOrDefault(name) + amount;
                };
                // The party is made after the fight begins: the members are read at its first event.
                hero.FightBegun += ctx => ctx.Schedule(SimTime.Zero, c => current = Attach(hero, c, all, members), "Measure");
                return hero;
            }, AplParser.ParseScript(actions));
            var result = sim.Run(SimTime.FromSeconds(profile.Settings.Dungeon!.TimeLimitSeconds), fights, 1, 1, Threads,
                fight: profile.Settings.FightFor(profile.Profile));
            var simFight = new SimFight
            {
                DeathsOn = deaths, Fights = result.Iterations, Seconds = result.DurationSeconds, Hps = result.MeanHps ?? 0,
                RawHps = result.MeanRawHps ?? 0, Dps = result.MeanDps,
            };
            // The members of every fight merged by name; deaths keep their fight's casts.
            var merged = new Dictionary<string, Member>();
            int fight = 0;
            foreach (var (members, casts, wipes) in all)
            {
                simFight.Wipes += wipes[0];
                foreach (var m in members)
                {
                    if (!merged.TryGetValue(m.Name, out var into))
                    {
                        into = new Member(m.Name, m.Role, m.Hero, m.IsHealer) { MaxHealth = m.MaxHealth };
                        merged[m.Name] = into;
                    }
                    into.Unmitigated += m.Unmitigated;
                    into.Loss += m.Loss;
                    into.DeadSeconds += m.DeadSeconds;
                    foreach (var (name, v) in m.AbsorbByName) into.AbsorbByName[name] = into.AbsorbByName.GetValueOrDefault(name) + v;
                    for (int i = 0; i < 3; i++)
                    {
                        into.Heal[i] += m.Heal[i];
                        into.Overheal[i] += m.Overheal[i];
                        into.Absorb[i] += m.Absorb[i];
                    }
                    // The series of the first 100 fights: the bursts and the death windows read them.
                    if (fight < 100)
                    {
                        var copy = new Member(m.Name + "#" + fight, m.Role, m.Hero, m.IsHealer) { MaxHealth = m.MaxHealth };
                        copy.Hits.AddRange(m.Hits);
                        copy.Heals.AddRange(m.Heals);
                        copy.Absorbs.AddRange(m.Absorbs);
                        copy.Samples.AddRange(m.Samples);
                        copy.Deaths.AddRange(m.Deaths);
                        simFight.Owners.Add((copy, casts));
                    }
                    into.Deaths.AddRange(m.Deaths);
                }
                fight++;
            }
            simFight.Members = [.. merged.Values];
            return simFight;
        }

        private static System.Text.Json.Nodes.JsonObject CombatantOf(byte[] raw, int id)
        {
            using var doc = JsonDocument.Parse(raw, new JsonDocumentOptions { MaxDepth = 256 });
            foreach (var e in doc.RootElement.GetProperty("events").EnumerateArray())
            {
                if (e.GetProperty("type").GetString() == "combatantinfo" && e.GetProperty("sourceID").GetInt32() == id)
                    return System.Text.Json.Nodes.JsonNode.Parse(e.GetRawText())!.AsObject();
            }
            throw new ArgumentException("no combatantinfo");
        }

        private static List<(double, string)> Attach(Hero hero, SimulationContext ctx, ConcurrentBag<(List<Member>, List<(double, string)>, int[])> all,
            Dictionary<PartyMember, Member> map)
        {
            var members = new List<Member>();
            var casts = new List<(double, string)>();
            var wipes = new int[1];
            var deadSince = new Dictionary<PartyMember, double>();
            map.Clear();
            foreach (var pm in ctx.Party)
            {
                var m = new Member(pm.Spec.Name, pm.Spec.Role, pm.Spec.Hero, pm.IsHero) { MaxHealth = pm.Health.Max };
                members.Add(m);
                map[pm] = m;
                pm.DamageTaken += (member, taken, hit, c) =>
                {
                    double t = c.CurrentTime.TotalSeconds;
                    m.Unmitigated += taken.Unmitigated;
                    m.Loss += taken.Amount;
                    m.Hits.Add((t, taken.Amount, taken.Unmitigated, hit.AbilityName));
                    if (taken.Absorbed > 0)
                    {
                        m.Absorb[0] += taken.Absorbed;
                        m.Absorbs.Add((t, taken.Absorbed, Source.Healer));
                    }
                    m.Samples.Add((t, member.Health.Current));
                    // The killing hit raises its result after the death.
                    if (member.Health.IsDead && m.Deaths.Count > 0 && m.Deaths[^1] is { Ability: "" } d && d.T == t)
                        m.Deaths[^1] = d with { Ability = hit.AbilityName };
                };
                pm.HealingTaken += (member, heal, source, ability, c) =>
                {
                    double t = c.CurrentTime.TotalSeconds;
                    m.Heal[0] += heal.Amount;
                    m.Overheal[0] += heal.Overheal;
                    m.Heals.Add((t, heal.Amount, Source.Healer));
                    m.Samples.Add((t, member.Health.Current));
                };
                pm.Died += (member, c) =>
                {
                    double t = c.CurrentTime.TotalSeconds;
                    var enemies = string.Join(", ", c.ActiveEnemies.GroupBy(e => e.Name).Select(g => $"{g.Key}×{g.Count()}").Take(4));
                    string casting = hero.CurrentCast is { } cast ? $"(casting {cast.Ability.Name} on {cast.Member?.Spec.Name})" : "";
                    if (c.Party.First(p => p.IsHero).Health.IsDead && !member.IsHero) casting += " (healer dead)";
                    m.Deaths.Add(new Death(t, "", enemies, casting));
                    m.Samples.Add((t, 0));
                    deadSince[member] = t;
                    if (c.Party.All(p => p.Health.IsDead)) wipes[0]++;
                };
                pm.Revived += (member, c) =>
                {
                    if (deadSince.Remove(member, out double since)) m.DeadSeconds += c.CurrentTime.TotalSeconds - since;
                };
            }
            all.Add((members, casts, wipes));
            return casts;
        }

        public void Write(StringBuilder text, LogFight log)
        {
            text.AppendLine($"sim, deaths {(DeathsOn ? "on" : "off")}: {Fights} fights of {Seconds:F0} s, MeanHps {Hps:F0} MeanRawHps {RawHps:F0} DPS {Dps:F0},"
                + $" deaths {Members.Sum(m => m.Deaths.Count) / (double)Fights:F2} a fight, wipes {Wipes / (double)Fights:F2} a fight");
            WriteMembers(text, Members, Seconds, Fights);
            // The bursts over the first 100 fights' series.
            foreach (var role in new[] { Role.Tank, Role.Healer, Role.Dps })
            {
                var b = Bursts(Owners.Where(o => o.Member.Role == role).Select(o => o.Member), Seconds);
                text.AppendLine($"  5 s loss / max health over the series, {role,-6}: p90 {b.P90:F3} p99 {b.P99:F3} over 0.5 {b.Over50:P2} over 1 {b.Over100:P2}");
            }
            if (!DeathsOn) return;
            int sampled = Math.Min(100, Fights);
            var series = Owners.Select(o => o.Member).ToList();
            var castsOf = Owners.ToDictionary(o => o.Member, o => o.Casts);
            // Chains of deaths: a death within 10 s of the one before is of its chain. The first death's role and killing hit.
            var chains = new Dictionary<string, int>();
            var sizes = new List<int>();
            foreach (var fight in series.GroupBy(m => m.Name[(m.Name.LastIndexOf('#') + 1)..]))
            {
                var deaths = fight.SelectMany(m => m.Deaths.Select(d => (m.Role, d.T, d.Ability))).OrderBy(d => d.T).ToList();
                for (int i = 0; i < deaths.Count;)
                {
                    int j = i + 1;
                    while (j < deaths.Count && deaths[j].T - deaths[j - 1].T <= 10) j++;
                    string key = $"{deaths[i].Role} by {deaths[i].Ability}";
                    chains[key] = chains.GetValueOrDefault(key) + 1;
                    sizes.Add(j - i);
                    i = j;
                }
            }
            text.AppendLine($"  chains of deaths: {sizes.Count / (double)sampled:F2} a fight, mean {(sizes.Count > 0 ? sizes.Average() : 0):F2} deaths; the first death of a chain:");
            foreach (var (key, count) in chains.OrderByDescending(c => c.Value).Take(10)) text.AppendLine($"    {key,-48} {count / (double)sampled,6:F2} a fight");
            foreach (var role in new[] { Role.Tank, Role.Healer, Role.Dps })
            {
                var killers = series.Where(m => m.Role == role).SelectMany(m => m.Deaths).GroupBy(d => d.Ability).OrderByDescending(g => g.Count()).Take(5)
                    .Select(g => $"{g.Key} {g.Count() / (double)sampled:F2}");
                text.AppendLine($"  {role} killed by: {string.Join(", ", killers)}");
            }
            // The deaths of the first fight in detail.
            WriteDeaths(text, series, sampled, (m, t) => Casts(castsOf[m], t), 60, m => m.Name.EndsWith("#0"));
        }
    }
}
