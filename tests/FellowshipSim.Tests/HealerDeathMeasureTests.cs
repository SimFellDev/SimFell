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
        var which = Environment.GetEnvironmentVariable("HEALER_DEATHS");
        var path = Path.Combine(TestPaths.RepositoryRoot, "data", "fights", file);
        if (which == null || (which != "all" && !which.Split(',').Contains(heroName, StringComparer.OrdinalIgnoreCase) && !which.Split(',').Contains(file))
            || !File.Exists(path))
        {
            output.WriteLine($"HEALER_DEATHS does not name {heroName} or there is no {file}.");
            return;
        }
        var fights = int.TryParse(Environment.GetEnvironmentVariable("HEALER_DEATHS_FIGHTS"), out var fightsParsed) ? fightsParsed : 100;
        var label = Environment.GetEnvironmentVariable("HEALER_DEATHS_LABEL") ?? "measure";
        var raw = File.ReadAllBytes(path);
        var log = LogFight.Read(raw, healerId);
        var text = new StringBuilder();
        text.AppendLine($"=== {heroName} {file} (label {label})");
        log.Write(text);
        foreach (var deaths in new[] { true, false })
        {
            var sim = SimFight.Run(raw, healerId, heroName, log.Name, fights, deaths);
            sim.Write(text, log);
            if (!deaths) WriteAbilities(text, log, sim);
        }
        output.WriteLine(text.ToString());
        var dir = Path.Combine(TestPaths.RepositoryRoot, "data", "research", "tank-healer", "healer-sim-deaths");
        Directory.CreateDirectory(dir);
        lock (FileLock) File.AppendAllText(Path.Combine(dir, $"{label}.txt"), text.ToString());
    }

    private static readonly object FileLock = new();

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
                    var hitFlags = hit.Preset?.Flags ?? TestFlags.NoRoll;
                    flags.TryAdd(slot.AbilityId, hitFlags);
                    flags.TryAdd(LogIds.Effect(hit.EffectId), hitFlags);
                }
            }
        }
        var byHero = new Dictionary<string, double[]>();
        var perFight = new List<DpsSelfFight>();
        foreach (var path in WholeFightFiles.All())
        {
            var raw = File.ReadAllBytes(path);
            var party = FightParty.Read(raw);
            var players = party.Members.Select(m => m.ActorId).ToHashSet();
            var dps = party.Members.Where(m => GameHeroData.ByName(m.Hero)?.Role == Role.Dps).ToDictionary(m => m.ActorId);
            if (dps.Count == 0) continue;
            var active = dps.Keys.ToDictionary(k => k, _ => new HashSet<int>());
            var sums = dps.Keys.ToDictionary(k => k, _ => new double[6]);
            using var doc = JsonDocument.Parse(raw, new JsonDocumentOptions { MaxDepth = 256 });
            foreach (var logEvent in doc.RootElement.GetProperty("events").EnumerateArray())
            {
                var type = logEvent.GetProperty("type").GetString()!;
                var source = logEvent.TryGetProperty("sourceID", out var sourceElement) ? sourceElement.GetInt32() : -1;
                var target = logEvent.TryGetProperty("targetID", out var targetElement) ? targetElement.GetInt32() : -1;
                if (!dps.TryGetValue(target, out var player)) continue;
                var ability = logEvent.TryGetProperty("abilityGameID", out var abilityElement) ? abilityElement.GetInt32() : 0;
                double Num(string key) => logEvent.TryGetProperty(key, out var value) && value.ValueKind == JsonValueKind.Number ? value.GetDouble() : 0;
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
                    case "damage" when !players.Contains(source) && logEvent.TryGetProperty("unmitigatedAmount", out var unmitigatedElement) && unmitigatedElement.ValueKind == JsonValueKind.Number:
                    {
                        var amount = Num("amount");
                        var absorbed = Num("absorbed");
                        var pre = amount - Math.Min(absorbed, amount) + absorbed;
                        sum[2] += pre;
                        if (!flags.TryGetValue(ability, out var damageFlags))
                        {
                            sum[5] += unmitigatedElement.GetDouble();
                            break;
                        }
                        if (active[target].Overlaps(ModelledAuras)) break;
                        sum[0] += pre;
                        sum[1] += unmitigatedElement.GetDouble() * ((damageFlags & EffectCalculationFlags.Armor) != 0 ? DamageTakenFormula.ArmorMultiplier(player.Armor) : 1.0);
                        break;
                    }
                }
            }
            foreach (var (id, sum) in sums)
            {
                var hero = dps[id].Hero;
                if (!byHero.TryGetValue(hero, out var into)) byHero[hero] = into = new double[6];
                for (var i = 0; i < 6; i++) into[i] += sum[i];
                perFight.Add(new DpsSelfFight(hero, Path.GetFileName(path).Replace(".raw.json", ""), sum));
            }
        }
        var text = new StringBuilder();
        text.AppendLine($"auras left out: {string.Join(", ", ModelledAuras.Order())}");
        foreach (var (hero, heroSums) in byHero.OrderBy(h => h.Key))
        {
            var fights = perFight.Where(p => p.Hero == hero).ToList();
            text.AppendLine($"{hero}: {fights.Count} players; outside the modelled auras, before absorbs {heroSums[0]:N0} over the formula's {heroSums[1]:N0} = {heroSums[0] / heroSums[1]:F4};"
                + $" own heals {heroSums[3]:N0} and own absorbs {heroSums[4]:N0} over before absorbs {heroSums[2]:N0} = {(heroSums[3] + heroSums[4]) / heroSums[2]:F4}; unmitigated of no slot {heroSums[5]:N0}");
            foreach (var (_, fight, playerSums) in fights)
                text.AppendLine($"  {fight,-28} mitigation {(playerSums[1] > 0 ? playerSums[0] / playerSums[1] : 0):F3}  own {(playerSums[2] > 0 ? (playerSums[3] + playerSums[4]) / playerSums[2] : 0):F3}");
        }
        output.WriteLine(text.ToString());
        var dir = Path.Combine(TestPaths.RepositoryRoot, "data", "research", "tank-healer", "healer-sim-deaths");
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "dps-self.txt"), text.ToString());
    }

    [Fact]
    public void Stops_And_Members_Hit_Of_Creature_Abilities()
    {
        if (Environment.GetEnvironmentVariable("HEALER_STOPS") is not { Length: > 0 } list) return;
        var dungeon = Environment.GetEnvironmentVariable("HEALER_STOPS_DUNGEON") ?? "Cithrel's Fall";
        var abilities = list.Split(',').Select(int.Parse).ToList();
        var slots = abilities.ToDictionary(a => a, a => GameCreatures.All.SelectMany(c => c.Abilities).First(s => s.AbilityId == a));
        var text = new StringBuilder();
        var totals = abilities.ToDictionary(a => a, _ => new long[8]);
        var seconds = abilities.ToDictionary(a => a, _ => new List<double>());
        var crowdControlSeconds = abilities.ToDictionary(a => a, _ => new List<double>());
        foreach (var path in WholeFightFiles.All())
        {
            var raw = File.ReadAllBytes(path);
            using var doc = JsonDocument.Parse(raw, new JsonDocumentOptions { MaxDepth = 256 });
            var root = doc.RootElement;
            var events = root.GetProperty("events");
            string? name = null;
            foreach (var logEvent in events.EnumerateArray())
            {
                if (logEvent.GetProperty("type").GetString() == "dungeonstart") { name = logEvent.TryGetProperty("name", out var nameElement) ? nameElement.GetString() : null; break; }
            }
            if (name != dungeon) continue;
            var party = FightParty.Read(raw);
            var roles = party.Members.ToDictionary(m => m.ActorId, m => GameHeroData.ByName(m.Hero)?.Role ?? Role.Dps);
            var tank = party.Members.FirstOrDefault(m => roles[m.ActorId] == Role.Tank)?.ActorId ?? -1;
            foreach (var ability in abilities)
            {
                var slot = slots[ability];
                var logIds = slot.Hits.Select(h => LogIds.Effect(h.EffectId)).Append(ability).ToHashSet();
                var window = slot.ChannelTime + 1.0;
                var begun = new Dictionary<ActorInstance, double>();
                var debuffed = new Dictionary<ActorInstance, double>();
                var casts = new List<StopCast>();
                var counts = new long[8];
                foreach (var logEvent in events.EnumerateArray())
                {
                    var type = logEvent.GetProperty("type").GetString()!;
                    var time = logEvent.GetProperty("timestamp").GetInt64() / 1000.0;
                    var source = logEvent.TryGetProperty("sourceID", out var sourceElement) ? sourceElement.GetInt32() : -1;
                    var instance = logEvent.TryGetProperty("sourceInstance", out var instanceElement) ? instanceElement.GetInt32() : 1;
                    var target = logEvent.TryGetProperty("targetID", out var targetElement) ? targetElement.GetInt32() : -1;
                    var id = logEvent.TryGetProperty("abilityGameID", out var abilityElement) ? abilityElement.GetInt32() : 0;
                    var fake = logEvent.TryGetProperty("fake", out var fakeElement) && fakeElement.GetBoolean();
                    switch (type)
                    {
                        case "applydebuff" when roles.ContainsKey(source):
                        {
                            var targetInstance = logEvent.TryGetProperty("targetInstance", out var instanceValue) ? instanceValue.GetInt32() : 1;
                            if (begun.TryGetValue(new ActorInstance(target, targetInstance), out var at) && !debuffed.ContainsKey(new ActorInstance(target, targetInstance))) debuffed[new ActorInstance(target, targetInstance)] = time - at;
                            break;
                        }
                        case "begincast" when !roles.ContainsKey(source):
                            if (begun.Remove(new ActorInstance(source, instance)))
                            {
                                counts[4]++;
                                if (debuffed.TryGetValue(new ActorInstance(source, instance), out var into)) crowdControlSeconds[ability].Add(into);
                            }
                            debuffed.Remove(new ActorInstance(source, instance));
                            if (id == ability)
                            {
                                begun[new ActorInstance(source, instance)] = time;
                                counts[0]++;
                            }
                            break;
                        case "cast" when id == ability && !fake && !roles.ContainsKey(source):
                            begun.Remove(new ActorInstance(source, instance));
                            casts.Add(new StopCast(time, roles.ContainsKey(target) ? target : tank, []));
                            counts[5]++;
                            break;
                        case "interrupt" when roles.TryGetValue(source, out var role)
                            && logEvent.TryGetProperty("extraAbilityGameID", out var extraElement) && extraElement.GetInt32() == ability:
                        {
                            var targetInstance = logEvent.TryGetProperty("targetInstance", out var instanceValue) ? instanceValue.GetInt32() : 1;
                            if (!begun.Remove(new ActorInstance(target, targetInstance), out var at)) break;
                            counts[role == Role.Tank ? 1 : role == Role.Dps ? 2 : 3]++;
                            seconds[ability].Add(time - at);
                            break;
                        }
                        case "death" when !roles.ContainsKey(target):
                        {
                            var targetInstance = logEvent.TryGetProperty("targetInstance", out var instanceValue) ? instanceValue.GetInt32() : 1;
                            begun.Remove(new ActorInstance(target, targetInstance));
                            break;
                        }
                        case "damage" when roles.ContainsKey(target) && logIds.Contains(id):
                            for (var i = casts.Count - 1; i >= 0 && time - casts[i].Time <= window; i--)
                            {
                                if (time >= casts[i].Time) { casts[i].Hit.Add(target); break; }
                            }
                            break;
                    }
                }
                var others = Math.Max(1, roles.Count - 1);
                foreach (var cast in casts)
                {
                    if (cast.Hit.Contains(cast.Picked)) counts[6]++;
                    counts[7] += cast.Hit.Count(m => m != cast.Picked);
                }
                text.AppendLine($"{ability} {slot.AbilityName,-22} {Path.GetFileName(path),-36} begun {counts[0],4} stops tank {counts[1],3} dps {counts[2],3} healer {counts[3],3} other {counts[4],3} completed {counts[5],4} picked {counts[6],4} others {counts[7],4} of {counts[5] * others,5}");
                for (var i = 0; i < 8; i++) totals[ability][i] += counts[i];
                _otherChances[ability] = _otherChances.GetValueOrDefault(ability) + counts[5] * others;
            }
        }
        foreach (var ability in abilities)
        {
            var abilityTotals = totals[ability];
            var stopSeconds = seconds[ability].Order().ToList();
            var orderedCcSeconds = crowdControlSeconds[ability].Order().ToList();
            text.AppendLine($"   {ability} stops with no interrupt after a player's debuff on the instance: {orderedCcSeconds.Count}, median {(orderedCcSeconds.Count > 0 ? orderedCcSeconds[orderedCcSeconds.Count / 2] : 0):F2} s into the cast");
            text.AppendLine($"== {ability} {slots[ability].AbilityName}: begun {abilityTotals[0]}, stops tank {abilityTotals[1]} dps {abilityTotals[2]} ({(abilityTotals[0] > 0 ? abilityTotals[2] / (double)abilityTotals[0] : 0):F3} of begun) healer {abilityTotals[3]} other {abilityTotals[4]} ({(abilityTotals[0] > 0 ? abilityTotals[4] / (double)abilityTotals[0] : 0):F3}),"
                + $" median {(stopSeconds.Count > 0 ? stopSeconds[stopSeconds.Count / 2] : 0):F2} s; completed {abilityTotals[5]}, picked {abilityTotals[6]} ({(abilityTotals[5] > 0 ? abilityTotals[6] / (double)abilityTotals[5] : 0):F3}), others {abilityTotals[7]} of {_otherChances.GetValueOrDefault(ability)} ({(_otherChances.GetValueOrDefault(ability) > 0 ? abilityTotals[7] / (double)_otherChances[ability] : 0):F3})");
        }
        output.WriteLine(text.ToString());
        var dir = Path.Combine(TestPaths.RepositoryRoot, "data", "research", "tank-healer", "healer-sim-deaths");
        Directory.CreateDirectory(dir);
        File.AppendAllText(Path.Combine(dir, "stops.txt"), text.ToString());
    }

    private readonly Dictionary<int, long> _otherChances = [];

    private static void WriteAbilities(StringBuilder text, LogFight log, SimFight sim)
    {
        var logBy = log.Members.Where(m => m.Role != Role.Tank).SelectMany(m => m.Hits)
            .GroupBy(h => h.Ability).ToDictionary(g => g.Key, g => g.Sum(h => h.Unmitigated) / log.Seconds);
        var series = sim.Owners.Where(o => o.Member.Role != Role.Tank).Select(o => o.Member).ToList();
        var fights = Math.Min(100, sim.Fights);
        var simBy = series.SelectMany(m => m.Hits).GroupBy(h => h.Ability)
            .ToDictionary(g => g.Key, g => g.Sum(h => h.Unmitigated) / (sim.Seconds * fights));
        text.AppendLine("  the non-tank members' unmitigated a second by ability, log against sim with no deaths:");
        foreach (var ability in logBy.Keys.Union(simBy.Keys).OrderByDescending(a => Math.Max(logBy.GetValueOrDefault(a), simBy.GetValueOrDefault(a))).Take(20))
        {
            var logRate = logBy.GetValueOrDefault(ability);
            var simRate = simBy.GetValueOrDefault(ability);
            text.AppendLine($"    {ability,-34} log {logRate,8:F0} sim {simRate,8:F0} ratio {(logRate > 0 ? simRate / logRate : 0),6:F2}");
        }
        text.AppendLine("  the absorbs on each role a second by absorb, log against sim with no deaths:");
        foreach (var role in new[] { Role.Tank, Role.Healer, Role.Dps })
        {
            var logAbs = log.Members.Where(m => m.Role == role).SelectMany(m => m.AbsorbByName).GroupBy(x => x.Key).ToDictionary(g => g.Key, g => g.Sum(x => x.Value) / log.Seconds);
            var simAbs = sim.Members.Where(m => m.Role == role).SelectMany(m => m.AbsorbByName).GroupBy(x => x.Key).ToDictionary(g => g.Key, g => g.Sum(x => x.Value) / (sim.Seconds * sim.Fights));
            foreach (var name in logAbs.Keys.Union(simAbs.Keys).OrderByDescending(n => Math.Max(logAbs.GetValueOrDefault(n), simAbs.GetValueOrDefault(n))).Take(6))
                text.AppendLine($"    {role,-6} {name,-34} log {logAbs.GetValueOrDefault(name),8:F0} sim {simAbs.GetValueOrDefault(name),8:F0}");
        }
    }

    private static readonly IReadOnlySet<int> ModelledAuras = MemberDamageTakenAuras.All;

    private static int LogIdOf(AuraDef aura) => aura.LogId;

    [Fact]
    public void A_Tanks_Auras_On_The_Other_Players()
    {
        if (Environment.GetEnvironmentVariable("HEALER_TANK_AURAS") != "1") return;
        var total = new Dictionary<string, double>();
        var under = new Dictionary<HeroUnderAura, double>();
        var fights = new Dictionary<string, List<string>>();
        var names = new Dictionary<int, string>();
        var perFight = new List<TankAuraFight>();
        foreach (var path in WholeFightFiles.All())
        {
            var raw = File.ReadAllBytes(path);
            var party = FightParty.Read(raw);
            var tank = party.Members.FirstOrDefault(m => GameHeroData.ByName(m.Hero)?.Role == Role.Tank);
            if (tank == null) continue;
            var allies = party.Members.Where(m => m != tank).Select(m => m.ActorId).ToHashSet();
            var players = party.Members.Select(m => m.ActorId).ToHashSet();
            var active = allies.ToDictionary(a => a, _ => new HashSet<int>());
            var fightTotal = 0.0;
            var fightUnder = new Dictionary<int, double>();
            using var doc = JsonDocument.Parse(raw, new JsonDocumentOptions { MaxDepth = 256 });
            var root = doc.RootElement;
            foreach (var abilityRecord in root.GetProperty("master_data").GetProperty("abilities").EnumerateArray())
                names.TryAdd(abilityRecord.GetProperty("gameID").GetInt32(), abilityRecord.GetProperty("name").GetString() ?? "");
            foreach (var logEvent in root.GetProperty("events").EnumerateArray())
            {
                var type = logEvent.GetProperty("type").GetString()!;
                var source = logEvent.TryGetProperty("sourceID", out var sourceElement) ? sourceElement.GetInt32() : -1;
                var target = logEvent.TryGetProperty("targetID", out var targetElement) ? targetElement.GetInt32() : -1;
                if (!active.TryGetValue(target, out var auras)) continue;
                var ability = logEvent.TryGetProperty("abilityGameID", out var abilityElement) ? abilityElement.GetInt32() : 0;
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
                    case "damage" when !players.Contains(source) && logEvent.TryGetProperty("unmitigatedAmount", out var unmitigatedElement) && unmitigatedElement.ValueKind == JsonValueKind.Number:
                        fightTotal += unmitigatedElement.GetDouble();
                        foreach (var aura in auras) fightUnder[aura] = fightUnder.GetValueOrDefault(aura) + unmitigatedElement.GetDouble();
                        break;
                }
            }
            total[tank.Hero] = total.GetValueOrDefault(tank.Hero) + fightTotal;
            foreach (var (aura, unmitigated) in fightUnder) under[new HeroUnderAura(tank.Hero, aura)] = under.GetValueOrDefault(new HeroUnderAura(tank.Hero, aura)) + unmitigated;
            perFight.Add(new TankAuraFight(tank.Hero, Path.GetFileName(path).Replace(".raw.json", ""), fightTotal, fightUnder));
        }
        var text = new StringBuilder();
        foreach (var (hero, sum) in total.OrderBy(t => t.Key))
        {
            var count = perFight.Count(f => f.Hero == hero);
            text.AppendLine($"{hero}: {count} fights, the allies' unmitigated {sum:N0}");
            foreach (var ((_, aura), unmitigated) in under.Where(x => x.Key.Hero == hero && x.Value >= 0.01 * sum).OrderByDescending(x => x.Value))
            {
                text.AppendLine($"  aura {aura} {names.GetValueOrDefault(aura),-30} {unmitigated / sum:F4} of the allies' unmitigated");
                foreach (var tankFight in perFight.Where(f => f.Hero == hero))
                    text.AppendLine($"    {tankFight.Fight,-28} {(tankFight.Total > 0 ? tankFight.Under.GetValueOrDefault(aura) / tankFight.Total : 0):F3}");
            }
        }
        output.WriteLine(text.ToString());
        var dir = Path.Combine(TestPaths.RepositoryRoot, "data", "research", "tank-healer", "healer-sim-deaths");
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "tank-auras.txt"), text.ToString());
    }

    [Theory]
    [MemberData(nameof(Fights))]
    public void Auras_On_The_Members_At_The_Enemies_Hits(string heroName, string file, int healerId)
    {
        var path = Path.Combine(TestPaths.RepositoryRoot, "data", "fights", file);
        if (Environment.GetEnvironmentVariable("HEALER_AURAS") != "1" || !File.Exists(path)) return;
        var raw = File.ReadAllBytes(path);
        var party = FightParty.Read(raw);
        var roles = party.Members.ToDictionary(m => m.ActorId, m => m.ActorId == healerId ? "healer" : GameHeroData.ByName(m.Hero)?.Role == Role.Tank ? "tank" : "dps");
        var heroes = party.Members.ToDictionary(m => m.ActorId, m => m.Hero);
        using var doc = JsonDocument.Parse(raw, new JsonDocumentOptions { MaxDepth = 256 });
        var root = doc.RootElement;
        var abilities = root.GetProperty("master_data").GetProperty("abilities").EnumerateArray()
            .GroupBy(a => a.GetProperty("gameID").GetInt32()).ToDictionary(g => g.Key, g => new AbilityInfo(g.First().GetProperty("name").GetString() ?? "", g.First().GetProperty("type").GetString() ?? ""));
        var active = roles.Keys.ToDictionary(k => k, _ => new HashSet<int>());
        var total = new Dictionary<string, DamageSum>();
        var byType = new Dictionary<RoleSchool, DamageSum>();
        var under = new Dictionary<RoleUnderAura, DamageSum>();
        var byHeroRole = new Dictionary<HeroInRole, DamageSum>();
        foreach (var logEvent in root.GetProperty("events").EnumerateArray())
        {
            var type = logEvent.GetProperty("type").GetString()!;
            var source = logEvent.TryGetProperty("sourceID", out var sourceElement) ? sourceElement.GetInt32() : -1;
            var target = logEvent.TryGetProperty("targetID", out var targetElement) ? targetElement.GetInt32() : -1;
            if (!roles.TryGetValue(target, out var role)) continue;
            var ability = logEvent.TryGetProperty("abilityGameID", out var abilityElement) ? abilityElement.GetInt32() : 0;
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
                    if (!logEvent.TryGetProperty("unmitigatedAmount", out var unmitigatedElement) || unmitigatedElement.ValueKind != JsonValueKind.Number) break;
                    var unmit = unmitigatedElement.GetDouble();
                    var amount = logEvent.TryGetProperty("amount", out var amountElement) ? amountElement.GetDouble() : 0;
                    var absorbed = logEvent.TryGetProperty("absorbed", out var absorbedElement) ? absorbedElement.GetDouble() : 0;
                    var pre = amount - Math.Min(absorbed, amount) + absorbed;
                    void Add<TKey>(Dictionary<TKey, DamageSum> sums, TKey key) where TKey : notnull
                    {
                        var current = sums.GetValueOrDefault(key);
                        sums[key] = new DamageSum(current.Unmitigated + unmit, current.BeforeAbsorbs + pre);
                    }
                    Add(total, role);
                    Add(byType, new RoleSchool(role, abilities.GetValueOrDefault(ability).Type ?? "?"));
                    if (absorbed == 0)
                    {
                        Add(byType, new RoleSchool(role + " no absorb", abilities.GetValueOrDefault(ability).Type ?? "?"));
                        Add(total, role + " no absorb");
                        if (!active[target].Overlaps(ModelledAuras)) Add(total, role + " no absorb, no modelled aura");
                    }
                    Add(byHeroRole, new HeroInRole(role, heroes[target]));
                    foreach (var aura in active[target]) Add(under, new RoleUnderAura(role, aura));
                    break;
                }
            }
        }
        var text = new StringBuilder();
        text.AppendLine($"=== {heroName} {file}");
        foreach (var (role, (totalUnmitigated, totalBeforeAbsorbs)) in total.OrderBy(x => x.Key))
        {
            text.AppendLine($"  {role}: before absorbs / unmitigated {totalBeforeAbsorbs / totalUnmitigated:F3} over {totalUnmitigated:N0}");
            foreach (var ((_, hero), damage) in byHeroRole.Where(x => x.Key.Role == role)) text.AppendLine($"    hero {hero,-10} {damage.BeforeAbsorbs / damage.Unmitigated:F3} over {damage.Unmitigated:N0}");
            foreach (var ((_, school), damage) in byType.Where(x => x.Key.Role == role).OrderByDescending(x => x.Value.Unmitigated))
                text.AppendLine($"    type {school,-4} {damage.Unmitigated / totalUnmitigated:P1} of the unmitigated, ratio {damage.BeforeAbsorbs / damage.Unmitigated:F3}");
            foreach (var ((_, aura), damage) in under.Where(x => x.Key.Role == role && x.Value.Unmitigated >= 0.02 * totalUnmitigated).OrderByDescending(x => x.Value.Unmitigated))
            {
                var outsideUnmitigated = totalUnmitigated - damage.Unmitigated;
                var outsideBeforeAbsorbs = totalBeforeAbsorbs - damage.BeforeAbsorbs;
                text.AppendLine($"    aura {aura,8} {abilities.GetValueOrDefault(aura).Name,-34} {damage.Unmitigated / totalUnmitigated,7:P1} under: {damage.BeforeAbsorbs / damage.Unmitigated:F3} without: {(outsideUnmitigated > 0 ? outsideBeforeAbsorbs / outsideUnmitigated : 0):F3}");
            }
        }
        output.WriteLine(text.ToString());
        var dir = Path.Combine(TestPaths.RepositoryRoot, "data", "research", "tank-healer", "healer-sim-deaths");
        Directory.CreateDirectory(dir);
        lock (FileLock) File.AppendAllText(Path.Combine(dir, "auras.txt"), text.ToString());
    }

    private enum Source { Healer, Self, Other }

    private readonly record struct DpsSelfFight(string Hero, string Fight, double[] Sums);

    private readonly record struct TankAuraFight(string Hero, string Fight, double Total, Dictionary<int, double> Under);

    private readonly record struct ActorInstance(int Actor, int Instance);

    private readonly record struct StopCast(double Time, int Picked, HashSet<int> Hit);

    private readonly record struct HeroUnderAura(string Hero, int Aura);

    private readonly record struct AbilityInfo(string Name, string Type);

    private readonly record struct DamageSum(double Unmitigated, double BeforeAbsorbs);

    private readonly record struct RoleSchool(string Role, string School);

    private readonly record struct RoleUnderAura(string Role, int Aura);

    private readonly record struct HeroInRole(string Role, string Hero);

    private readonly record struct HitTaken(double Time, double Loss, double Unmitigated, string Ability);

    private readonly record struct SourcedAmount(double Time, double Amount, Source Source);

    private readonly record struct HealthSample(double Time, double Health);

    private readonly record struct DeathWindow(double Loss, double Healer, double Self, double Other, double Absorbed, double HealthTenSecondsBefore, double HealthFiveSecondsBefore, double HealthTwoSecondsBefore);

    private readonly record struct BurstShares(double Percentile90, double Percentile99, double Over50, double Over100);

    private readonly record struct DeathRow(Member Member, Death Death, DeathWindow Window);

    private readonly record struct HealerCast(double Time, string Ability);

    private readonly record struct EnemyHit(double Time, string Enemy);

    private readonly record struct MemberCasts(Member Member, List<HealerCast> Casts);

    private readonly record struct SimFightMembers(List<Member> Members, List<HealerCast> Casts, int[] Wipes);

    private readonly record struct ChainDeath(Role Role, double Time, string Ability);

    private sealed class Member(string name, Role role, string hero, bool isHealer)
    {
        public readonly string Name = name;
        public readonly Role Role = role;
        public readonly string Hero = hero;
        public readonly bool IsHealer = isHealer;
        public double MaxHealth;
        public double Unmitigated, Loss;
        public readonly double[] Heal = new double[3], Overheal = new double[3], Absorb = new double[3];
        public readonly List<HitTaken> Hits = [];
        public readonly List<SourcedAmount> Heals = [];
        public readonly List<SourcedAmount> Absorbs = [];
        public readonly Dictionary<string, double> AbsorbByName = [];
        public readonly List<HealthSample> Samples = [];
        public readonly List<Death> Deaths = [];
        public double DeadSeconds;
    }

    private sealed record Death(double Time, string Ability, string Enemies, string Casting);

    private static Source SourceOf(int source, int target, int healer) =>
        source == healer ? Source.Healer : source == target ? Source.Self : Source.Other;

    private static double HealthAt(Member member, double time)
    {
        var health = member.MaxHealth;
        foreach (var (sampleTime, sampleHealth) in member.Samples)
        {
            if (sampleTime > time) break;
            health = sampleHealth;
        }
        return health;
    }

    private static DeathWindow WindowOf(Member member, double time)
    {
        var from = time - Window;
        var loss = member.Hits.Where(h => h.Time > from && h.Time <= time).Sum(h => h.Loss);
        var heal = new double[3];
        foreach (var healed in member.Heals.Where(h => h.Time > from && h.Time <= time)) heal[(int)healed.Source] += healed.Amount;
        var absorbed = member.Absorbs.Where(a => a.Time > from && a.Time <= time).Sum(a => a.Amount);
        var max = Math.Max(1, member.MaxHealth);
        return new DeathWindow(loss / max, heal[0] / max, heal[1] / max, heal[2] / max, absorbed / max,
            HealthAt(member, from) / max, HealthAt(member, time - 5) / max, HealthAt(member, time - 2) / max);
    }

    private static BurstShares Bursts(IEnumerable<Member> members, double seconds)
    {
        var all = new List<double>();
        foreach (var member in members)
        {
            var length = (int)Math.Ceiling(seconds) + 1;
            var perSecond = new double[length];
            foreach (var hit in member.Hits)
            {
                var second = (int)hit.Time;
                if (second >= 0 && second < length) perSecond[second] += hit.Loss;
            }
            var rolling = 0.0;
            for (var i = 0; i < length; i++)
            {
                rolling += perSecond[i];
                if (i >= BurstSeconds) rolling -= perSecond[i - (int)BurstSeconds];
                if (rolling > 0) all.Add(rolling / Math.Max(1, member.MaxHealth));
            }
        }
        if (all.Count == 0) return new BurstShares(0.0, 0.0, 0.0, 0.0);
        all.Sort();
        return new BurstShares(all[(int)(0.9 * (all.Count - 1))], all[(int)(0.99 * (all.Count - 1))], all.Count(v => v > 0.5) / (double)all.Count,
            all.Count(v => v > 1) / (double)all.Count);
    }

    private static void WriteMembers(StringBuilder text, IReadOnlyList<Member> members, double seconds, int fights)
    {
        var totalSeconds = seconds * fights;
        text.AppendLine($"  {"member",-14} {"role",-6} {"hero",-8} {"max hp",8} {"unmit/s",9} {"loss/s",8} {"heal:healer",11} {"self",7} {"other",7} {"abs:healer",10} {"self",7} {"other",7} {"overheal hlr",12} {"deaths",7} {"dead s",7}");
        foreach (var member in members)
        {
            text.AppendLine($"  {member.Name,-14} {member.Role,-6} {member.Hero,-8} {member.MaxHealth,8:F0} {member.Unmitigated / totalSeconds,9:F0} {member.Loss / totalSeconds,8:F0} {member.Heal[0] / totalSeconds,11:F0} {member.Heal[1] / totalSeconds,7:F0} {member.Heal[2] / totalSeconds,7:F0} {member.Absorb[0] / totalSeconds,10:F0} {member.Absorb[1] / totalSeconds,7:F0} {member.Absorb[2] / totalSeconds,7:F0} {member.Overheal[0] / totalSeconds,12:F0} {member.Deaths.Count / (double)fights,7:F2} {member.DeadSeconds / fights,7:F0}");
        }
        foreach (var role in new[] { Role.Tank, Role.Healer, Role.Dps })
        {
            var bursts = Bursts(members.Where(m => m.Role == role), seconds);
            text.AppendLine($"  5 s loss / max health, {role,-6}: p90 {bursts.Percentile90:F3} p99 {bursts.Percentile99:F3} over 0.5 {bursts.Over50:P2} over 1 {bursts.Over100:P2}");
        }
    }

    private static void WriteDeaths(StringBuilder text, IReadOnlyList<Member> members, int fights, Func<Member, double, string> healerCasts, int detail,
        Func<Member, bool> detailOf)
    {
        var rows = members.SelectMany(m => m.Deaths.Select(d => new DeathRow(m, d, WindowOf(m, d.Time)))).ToList();
        foreach (var role in new[] { Role.Tank, Role.Healer, Role.Dps })
        {
            var roleRows = rows.Where(x => x.Member.Role == role).ToList();
            if (roleRows.Count == 0) continue;
            text.AppendLine($"  deaths of {role,-6} {roleRows.Count / (double)fights,7:F2} a fight; 10 s before (share of max hp): loss {roleRows.Average(x => x.Window.Loss):F2}"
                + $" heal healer {roleRows.Average(x => x.Window.Healer):F2} self {roleRows.Average(x => x.Window.Self):F2} other {roleRows.Average(x => x.Window.Other):F2} absorbed {roleRows.Average(x => x.Window.Absorbed):F2}"
                + $" health at -10 s {roleRows.Average(x => x.Window.HealthTenSecondsBefore):F2} -5 s {roleRows.Average(x => x.Window.HealthFiveSecondsBefore):F2} -2 s {roleRows.Average(x => x.Window.HealthTwoSecondsBefore):F2}");
        }
        foreach (var abilityGroup in rows.GroupBy(x => x.Death.Ability).OrderByDescending(g => g.Count()).Take(8))
            text.AppendLine($"    killing ability {abilityGroup.Key,-34} {abilityGroup.Count() / (double)fights,7:F2} a fight");
        var times = rows.Select(x => x.Death.Time).OrderBy(t => t).ToList();
        if (times.Count > 0)
        {
            text.AppendLine($"    death times: first quartile {times[times.Count / 4]:F0} s, median {times[times.Count / 2]:F0} s");
        }
        foreach (var (member, death, window) in rows.Where(x => detailOf(x.Member)).OrderBy(x => x.Member.Name).ThenBy(x => x.Death.Time).Take(detail))
        {
            text.AppendLine($"    {death.Time,8:F1} s {member.Name,-12} {member.Role,-6} by {death.Ability,-28} loss {window.Loss:F2} heal {window.Healer:F2}/{window.Self:F2}/{window.Other:F2} abs {window.Absorbed:F2}"
                + $" health {window.HealthTenSecondsBefore:F2} {window.HealthFiveSecondsBefore:F2} {window.HealthTwoSecondsBefore:F2} | {death.Enemies} | healer: {healerCasts(member, death.Time)} {death.Casting}");
        }
    }

    private sealed class LogFight
    {
        public string Name = "";
        public double Seconds;
        public List<Member> Members = [];
        public List<HealerCast> HealerCasts = [];
        public int Resurrects;

        public static LogFight Read(byte[] raw, int healerId)
        {
            var fight = new LogFight();
            var party = FightParty.Read(raw);
            using var doc = JsonDocument.Parse(raw, new JsonDocumentOptions { MaxDepth = 256 });
            var root = doc.RootElement;
            var fightElement = root.GetProperty("fight");
            var start = fightElement.GetProperty("startTime").GetInt64();
            fight.Seconds = (fightElement.GetProperty("endTime").GetInt64() - start) / 1000.0;
            var abilities = root.GetProperty("master_data").GetProperty("abilities").EnumerateArray()
                .GroupBy(a => a.GetProperty("gameID").GetInt32()).ToDictionary(g => g.Key, g => g.First().GetProperty("name").GetString() ?? "");
            var names = root.GetProperty("master_data").GetProperty("actors").EnumerateArray()
                .GroupBy(a => a.GetProperty("id").GetInt32()).ToDictionary(g => g.Key, g => g.First().GetProperty("name").GetString() ?? "");
            var byId = new Dictionary<int, Member>();
            foreach (var partyMember in party.Members)
            {
                var record = GameHeroData.ByName(partyMember.Hero);
                var created = new Member(partyMember.Name, record?.Role ?? Role.Dps, partyMember.Hero, partyMember.ActorId == healerId) { MaxHealth = partyMember.MaxHealth };
                byId[partyMember.ActorId] = created;
                fight.Members.Add(created);
            }
            fight.Name = byId[healerId].Name;
            var maxes = byId.Keys.ToDictionary(k => k, _ => new List<double>());
            var deadSince = new Dictionary<int, double>();
            var recent = byId.Keys.ToDictionary(k => k, _ => new List<EnemyHit>());
            foreach (var logEvent in root.GetProperty("events").EnumerateArray())
            {
                var type = logEvent.GetProperty("type").GetString()!;
                var time = (logEvent.GetProperty("timestamp").GetInt64() - start) / 1000.0;
                var source = logEvent.TryGetProperty("sourceID", out var sourceElement) ? sourceElement.GetInt32() : -1;
                var target = logEvent.TryGetProperty("targetID", out var targetElement) ? targetElement.GetInt32() : -1;
                double Num(string key) => logEvent.TryGetProperty(key, out var value) && value.ValueKind == JsonValueKind.Number ? value.GetDouble() : 0;
                string Ability() => abilities.GetValueOrDefault(logEvent.TryGetProperty("abilityGameID", out var abilityElement) ? abilityElement.GetInt32() : 0, "?");
                if (byId.ContainsKey(source) && type is "cast" or "damage" or "heal" or "begincast" && deadSince.Remove(source, out var since))
                    byId[source].DeadSeconds += time - since;
                if (byId.TryGetValue(target, out var member) && logEvent.TryGetProperty("targetResources", out var targetResources) && targetResources.ValueKind == JsonValueKind.Object
                    && targetResources.TryGetProperty("hitPoints", out var hp) && type != "death")
                {
                    member.Samples.Add(new HealthSample(time, hp.GetDouble()));
                    if (targetResources.TryGetProperty("maxHitPoints", out var maxPoints)) maxes[target].Add(maxPoints.GetDouble());
                }
                switch (type)
                {
                    case "damage" when member != null && !byId.ContainsKey(source):
                    {
                        var amount = Num("amount");
                        var absorbed = Num("absorbed");
                        var loss = Math.Max(amount - absorbed, 0);
                        member.Unmitigated += Num("unmitigatedAmount");
                        member.Loss += loss;
                        member.Hits.Add(new HitTaken(time, loss, Num("unmitigatedAmount"), Ability()));
                        recent[target].Add(new EnemyHit(time, names.GetValueOrDefault(source, "?")));
                        break;
                    }
                    case "heal" when member != null && byId.ContainsKey(source):
                    {
                        var src = SourceOf(source, target, healerId);
                        member.Heal[(int)src] += Num("amount");
                        member.Overheal[(int)src] += Num("overheal");
                        member.Heals.Add(new SourcedAmount(time, Num("amount"), src));
                        break;
                    }
                    case "absorbed" when member != null && byId.ContainsKey(source):
                    {
                        var src = SourceOf(source, target, healerId);
                        member.Absorb[(int)src] += Num("amount");
                        member.Absorbs.Add(new SourcedAmount(time, Num("amount"), src));
                        var absorbName = src == Source.Healer ? Ability() : $"{Ability()} ({src})";
                        member.AbsorbByName[absorbName] = member.AbsorbByName.GetValueOrDefault(absorbName) + Num("amount");
                        break;
                    }
                    case "death" when member != null:
                    {
                        var enemies = string.Join(", ", recent[target].Where(r => r.Time > time - Window).GroupBy(r => r.Enemy).OrderByDescending(g => g.Count()).Take(3).Select(g => g.Key));
                        member.Deaths.Add(new Death(time, Ability(), enemies, ""));
                        member.Samples.Add(new HealthSample(time, 0.0));
                        deadSince[target] = time;
                        break;
                    }
                    case "resurrect" when member != null:
                        fight.Resurrects++;
                        break;
                    case "cast" when source == healerId && !(logEvent.TryGetProperty("fake", out var fakeElement) && fakeElement.GetBoolean()):
                        fight.HealerCasts.Add(new HealerCast(time, Ability()));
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

    private static string Casts(IEnumerable<HealerCast> casts, double time) =>
        string.Join(" ", casts.Where(c => c.Time > time - Window && c.Time <= time).GroupBy(c => c.Ability).Select(g => $"{g.Key}×{g.Count()}"));

    private sealed class SimFight
    {
        public bool DeathsOn;
        public int Fights;
        public double Seconds;
        public double Hps, RawHps, Dps;
        public int Wipes;
        public List<Member> Members = [];
        public readonly List<MemberCasts> Owners = [];

        public static SimFight Run(byte[] raw, int healerId, string heroName, string logName, int fights, bool deaths)
        {
            var combatant = CombatantOf(raw, healerId);
            var build = CharacterReader.FromCombatantInfo(combatant, logName, heroName);
            var actions = DefaultActionLists.Read(heroName, DefaultActionLists.DefaultName)!;
            var settings = new SimSettings(fights, 0, DegreeOfParallelism: Threads, IncomingDamage: true, Deaths: deaths);
            var profile = SimProfile.FromFight(new SimcProfile(build, actions), settings, raw, healerId);
            var all = new ConcurrentBag<SimFightMembers>();
            var sim = new MonteCarloSimulator(() =>
            {
                var hero = HeroImporter.Import(build);
                List<HealerCast>? current = null;
                hero.OnCastCompleted += (ability, _, at) => current?.Add(new HealerCast(at.TotalSeconds, ability.Name));
                var members = new Dictionary<PartyMember, Member>();
                hero.OnAbsorbed += (absorb, pm, amount, _) =>
                {
                    if (!members.TryGetValue(pm, out var tracked)) return;
                    var name = absorb.Ability?.Name ?? $"effect {absorb.EffectId}";
                    tracked.AbsorbByName[name] = tracked.AbsorbByName.GetValueOrDefault(name) + amount;
                };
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
            var merged = new Dictionary<string, Member>();
            var fight = 0;
            foreach (var (members, casts, wipes) in all)
            {
                simFight.Wipes += wipes[0];
                foreach (var member in members)
                {
                    if (!merged.TryGetValue(member.Name, out var into))
                    {
                        into = new Member(member.Name, member.Role, member.Hero, member.IsHealer) { MaxHealth = member.MaxHealth };
                        merged[member.Name] = into;
                    }
                    into.Unmitigated += member.Unmitigated;
                    into.Loss += member.Loss;
                    into.DeadSeconds += member.DeadSeconds;
                    foreach (var (name, absorbed) in member.AbsorbByName) into.AbsorbByName[name] = into.AbsorbByName.GetValueOrDefault(name) + absorbed;
                    for (var i = 0; i < 3; i++)
                    {
                        into.Heal[i] += member.Heal[i];
                        into.Overheal[i] += member.Overheal[i];
                        into.Absorb[i] += member.Absorb[i];
                    }
                    if (fight < 100)
                    {
                        var copy = new Member(member.Name + "#" + fight, member.Role, member.Hero, member.IsHealer) { MaxHealth = member.MaxHealth };
                        copy.Hits.AddRange(member.Hits);
                        copy.Heals.AddRange(member.Heals);
                        copy.Absorbs.AddRange(member.Absorbs);
                        copy.Samples.AddRange(member.Samples);
                        copy.Deaths.AddRange(member.Deaths);
                        simFight.Owners.Add(new MemberCasts(copy, casts));
                    }
                    into.Deaths.AddRange(member.Deaths);
                }
                fight++;
            }
            simFight.Members = [.. merged.Values];
            return simFight;
        }

        private static System.Text.Json.Nodes.JsonObject CombatantOf(byte[] raw, int id)
        {
            using var doc = JsonDocument.Parse(raw, new JsonDocumentOptions { MaxDepth = 256 });
            foreach (var logEvent in doc.RootElement.GetProperty("events").EnumerateArray())
            {
                if (logEvent.GetProperty("type").GetString() == "combatantinfo" && logEvent.GetProperty("sourceID").GetInt32() == id)
                    return System.Text.Json.Nodes.JsonNode.Parse(logEvent.GetRawText())!.AsObject();
            }
            throw new ArgumentException("no combatantinfo");
        }

        private static List<HealerCast> Attach(Hero hero, SimulationContext ctx, ConcurrentBag<SimFightMembers> all,
            Dictionary<PartyMember, Member> map)
        {
            var members = new List<Member>();
            var casts = new List<HealerCast>();
            var wipes = new int[1];
            var deadSince = new Dictionary<PartyMember, double>();
            map.Clear();
            foreach (var partyMember in ctx.Party)
            {
                var tally = new Member(partyMember.Spec.Name, partyMember.Spec.Role, partyMember.Spec.Hero, partyMember.IsHero) { MaxHealth = partyMember.Health.Max };
                members.Add(tally);
                map[partyMember] = tally;
                partyMember.DamageTaken += (member, taken, hit, c) =>
                {
                    var time = c.CurrentTime.TotalSeconds;
                    tally.Unmitigated += taken.Unmitigated;
                    tally.Loss += taken.Amount;
                    tally.Hits.Add(new HitTaken(time, taken.Amount, taken.Unmitigated, hit.AbilityName));
                    if (taken.Absorbed > 0)
                    {
                        tally.Absorb[0] += taken.Absorbed;
                        tally.Absorbs.Add(new SourcedAmount(time, taken.Absorbed, Source.Healer));
                    }
                    tally.Samples.Add(new HealthSample(time, member.Health.Current));
                    if (member.Health.IsDead && tally.Deaths.Count > 0 && tally.Deaths[^1] is { Ability: "" } pendingDeath && pendingDeath.Time == time)
                        tally.Deaths[^1] = pendingDeath with { Ability = hit.AbilityName };
                };
                partyMember.HealingTaken += (member, heal, source, ability, c) =>
                {
                    var time = c.CurrentTime.TotalSeconds;
                    tally.Heal[0] += heal.Amount;
                    tally.Overheal[0] += heal.Overheal;
                    tally.Heals.Add(new SourcedAmount(time, heal.Amount, Source.Healer));
                    tally.Samples.Add(new HealthSample(time, member.Health.Current));
                };
                partyMember.Died += (member, c) =>
                {
                    var time = c.CurrentTime.TotalSeconds;
                    var enemies = string.Join(", ", c.ActiveEnemies.GroupBy(e => e.Name).Select(g => $"{g.Key}×{g.Count()}").Take(4));
                    var casting = hero.CurrentCast is { } cast ? $"(casting {cast.Ability.Name} on {cast.Member?.Spec.Name})" : "";
                    if (c.Party.First(p => p.IsHero).Health.IsDead && !member.IsHero) casting += " (healer dead)";
                    tally.Deaths.Add(new Death(time, "", enemies, casting));
                    tally.Samples.Add(new HealthSample(time, 0.0));
                    deadSince[member] = time;
                    if (c.Party.All(p => p.Health.IsDead)) wipes[0]++;
                };
                partyMember.Revived += (member, c) =>
                {
                    if (deadSince.Remove(member, out var since)) tally.DeadSeconds += c.CurrentTime.TotalSeconds - since;
                };
            }
            all.Add(new SimFightMembers(members, casts, wipes));
            return casts;
        }

        public void Write(StringBuilder text, LogFight log)
        {
            text.AppendLine($"sim, deaths {(DeathsOn ? "on" : "off")}: {Fights} fights of {Seconds:F0} s, MeanHps {Hps:F0} MeanRawHps {RawHps:F0} DPS {Dps:F0},"
                + $" deaths {Members.Sum(m => m.Deaths.Count) / (double)Fights:F2} a fight, wipes {Wipes / (double)Fights:F2} a fight");
            WriteMembers(text, Members, Seconds, Fights);
            foreach (var role in new[] { Role.Tank, Role.Healer, Role.Dps })
            {
                var bursts = Bursts(Owners.Where(o => o.Member.Role == role).Select(o => o.Member), Seconds);
                text.AppendLine($"  5 s loss / max health over the series, {role,-6}: p90 {bursts.Percentile90:F3} p99 {bursts.Percentile99:F3} over 0.5 {bursts.Over50:P2} over 1 {bursts.Over100:P2}");
            }
            if (!DeathsOn) return;
            var sampled = Math.Min(100, Fights);
            var series = Owners.Select(o => o.Member).ToList();
            var castsOf = Owners.ToDictionary(o => o.Member, o => o.Casts);
            var chains = new Dictionary<string, int>();
            var sizes = new List<int>();
            foreach (var fight in series.GroupBy(m => m.Name[(m.Name.LastIndexOf('#') + 1)..]))
            {
                var deaths = fight.SelectMany(m => m.Deaths.Select(d => new ChainDeath(m.Role, d.Time, d.Ability))).OrderBy(d => d.Time).ToList();
                for (var deathIndex = 0; deathIndex < deaths.Count;)
                {
                    var chainEnd = deathIndex + 1;
                    while (chainEnd < deaths.Count && deaths[chainEnd].Time - deaths[chainEnd - 1].Time <= 10) chainEnd++;
                    var key = $"{deaths[deathIndex].Role} by {deaths[deathIndex].Ability}";
                    chains[key] = chains.GetValueOrDefault(key) + 1;
                    sizes.Add(chainEnd - deathIndex);
                    deathIndex = chainEnd;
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
            WriteDeaths(text, series, sampled, (m, t) => Casts(castsOf[m], t), 60, m => m.Name.EndsWith("#0"));
        }
    }
}
