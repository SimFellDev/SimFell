using System.Collections.Concurrent;
using System.Text.Json;
using FellowshipSim.Core.APL;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Heroes.Meiko.Abilities;
using FellowshipSim.Core.Import;
using FellowshipSim.Engine;
using FellowshipSim.Engine.Replay;
using Xunit.Abstractions;

namespace FellowshipSim.Tests;

/// <summary>
/// Meiko's tank sims of three imported fights with a Meiko tank, in the dungeons of a merged WP16 run (Empyrean Sands
/// 7Zmfx9gq6HjvThzc fight 2 and GXFz3pZ94aQr2chV fight 3, Cithrel's Fall Hzc78X3TFPvMVnhb fight 3): the log's character,
/// dungeon and party, Meiko's default action list, <c>incoming_damage=true</c>, 500 fights at 4 threads, against the log's
/// numbers a second of the fight. MEIKO_SIM=1 runs the sims against the logs' numbers. Without the files the tests do nothing.
/// </summary>
public class MeikoTankSimTests(ITestOutputHelper output)
{
    private const int Fights = 500;
    private const int Threads = 4;


    /// <summary>The defensive abilities whose casts a minute the sim and the log compare.</summary>
    private static readonly (int Id, string Name)[] Defensives =
    [
        (StoneShield.AbilityId, StoneShield.AbilityName),
        (Serenity.AbilityId, Serenity.AbilityName),
        (TwinSoulsBulwark.AbilityId, TwinSoulsBulwark.AbilityName),
        (SpiritedVortex.AbilityId, SpiritedVortex.AbilityName),
        (DoublePalmStrike.AbilityId, DoublePalmStrike.AbilityName),
    ];

    /// <summary>
    /// A tank's numbers a second of a fight, the log's or the sim's. <see cref="CastsPerMinute"/> has every ability the hero
    /// cast, by ability ID.
    /// </summary>
    /// <summary>Name of each ability a sim's Meiko cast, by ability ID.</summary>
    private static readonly ConcurrentDictionary<int, string> AbilityNames = new();

    public sealed record TankNumbers(double Seconds, double Dtps, double NetDamage, double SelfHealing, double SelfAbsorbed, double Dps,
        IReadOnlyDictionary<int, double> CastsPerMinute);

    /// <summary>
    /// The log's numbers of <paramref name="player"/> (data/research/tank-healer/absorb-driver/answer.md). L is Σ
    /// <see cref="HitTakenPair.LogHealthLoss"/> over the hits of the slice's exact replay, X the parts of other players'
    /// <c>absorbed</c> events on the hero's enemy hits, O the parts of its own, and H the hero's heals on itself. DTPS is L + X,
    /// the net damage L + X − H, self-healing the hero's heals on itself with their overheal, self-absorbed O. DPS is the damage
    /// of the hero and its pets on enemies, absorbed parts included.
    /// </summary>
    public static TankNumbers LogNumbers(byte[] raw, int player)
    {
        var script = ReplayScript.FromJson(ReplayScriptBuilder.Build(raw, player));
        double lost = new ReplayDriver(ReplayDriver.CreateHero(script), script, new ReplayOptions { StopOnFirstFailure = false }).Run()
            .HitsTaken.Sum(p => p.LogHealthLoss);
        using var doc = JsonDocument.Parse(raw);
        var root = doc.RootElement;
        var fight = root.GetProperty("fight");
        double seconds = (fight.GetProperty("endTime").GetInt64() - fight.GetProperty("startTime").GetInt64()) / 1000.0;
        var players = fight.GetProperty("friendlyPlayers").EnumerateArray().Select(p => p.GetInt32()).ToHashSet();
        var pets = root.GetProperty("master_data").GetProperty("actors").EnumerateArray()
            .Where(a => a.TryGetProperty("petOwner", out var o) && o.ValueKind == JsonValueKind.Number && o.GetInt32() == player)
            .Select(a => a.GetProperty("id").GetInt32()).ToHashSet();
        double other = 0, own = 0, heal = 0, overheal = 0, damage = 0;
        var casts = new Dictionary<int, int>();
        foreach (var e in root.GetProperty("events").EnumerateArray())
        {
            string type = e.GetProperty("type").GetString()!;
            int src = e.TryGetProperty("sourceID", out var s) ? s.GetInt32() : int.MinValue;
            int tgt = e.TryGetProperty("targetID", out var t) ? t.GetInt32() : int.MinValue;
            double value = e.TryGetProperty("amount", out var a) ? a.GetDouble() : 0;
            switch (type)
            {
                case "damage":
                    double absorbed = e.TryGetProperty("absorbed", out var b) ? b.GetDouble() : 0;
                    if ((src == player || pets.Contains(src)) && !players.Contains(tgt)) damage += value + absorbed;
                    break;
                case "absorbed":
                    if (tgt == player && e.TryGetProperty("attackerID", out var attacker) && !players.Contains(attacker.GetInt32()))
                    {
                        if (src == player) own += value; else other += value;
                    }
                    break;
                case "heal":
                    if (tgt == player && src == player)
                    {
                        heal += value;
                        overheal += e.TryGetProperty("overheal", out var o) ? o.GetDouble() : 0;
                    }
                    break;
                case "cast":
                    if (src == player) casts[e.GetProperty("abilityGameID").GetInt32()] = casts.GetValueOrDefault(e.GetProperty("abilityGameID").GetInt32()) + 1;
                    break;
            }
        }
        return new TankNumbers(seconds, (lost + other) / seconds, (lost + other - heal) / seconds, (heal + overheal) / seconds, own / seconds,
            damage / seconds, casts.ToDictionary(c => c.Key, c => c.Value / (seconds / 60)));
    }

    /// <summary>
    /// The sim of <paramref name="raw"/> with its player <paramref name="player"/> as the hero: the log's character, dungeon and
    /// party, <paramref name="actions"/> (Meiko's default list by default), <c>incoming_damage=true</c>.
    /// </summary>
    public static (MonteCarloResult Result, TankNumbers Numbers) Sim(byte[] raw, int player, string? actions = null, int fights = Fights)
    {
        actions ??= DefaultActionLists.Read("Meiko", DefaultActionLists.DefaultName)!;
        using var doc = JsonDocument.Parse(raw);
        var combatant = doc.RootElement.GetProperty("events").EnumerateArray()
            .First(e => e.GetProperty("type").ValueEquals("combatantinfo") && e.GetProperty("sourceID").GetInt32() == player);
        var build = CharacterReader.FromCombatantInfo(System.Text.Json.Nodes.JsonNode.Parse(combatant.GetRawText())!.AsObject(), "Meiko", "Meiko");
        var settings = new SimSettings(fights, 0, DegreeOfParallelism: Threads, IncomingDamage: true);
        var profile = SimProfile.FromFight(new SimcProfile(build, actions), settings, raw, player);
        var dungeon = profile.Settings.Dungeon!;
        var casts = new ConcurrentDictionary<int, int>();
        var simulator = new MonteCarloSimulator(() =>
        {
            var hero = HeroImporter.Import(build);
            hero.OnCastCompleted += (ability, _, _) =>
            {
                casts.AddOrUpdate(ability.Id, 1, (_, n) => n + 1);
                AbilityNames.TryAdd(ability.Id, ability.Name);
            };
            return hero;
        }, AplParser.ParseScript(actions));
        var result = simulator.Run(SimTime.FromSeconds(dungeon.TimeLimitSeconds), fights, 1, 1, Threads, fight: profile.Settings.FightFor(profile.Profile));
        double seconds = result.DurationSeconds;
        double heal = result.Healing?.Sum(h => h.HeroAmount + h.HeroOverheal) ?? 0;
        double absorbed = result.Healing?.Sum(h => h.Absorbed) ?? 0;
        var numbers = new TankNumbers(seconds, result.MeanDtps ?? 0, result.MeanExternalHealingRequired ?? 0, heal / seconds, absorbed / seconds,
            result.MeanDps, casts.ToDictionary(c => c.Key, c => c.Value / (double)result.Iterations / (seconds / 60)));
        return (result, numbers);
    }

    public static IEnumerable<object[]> Cases =>
    [
        ["7Zmfx9gq6HjvThzc_fight2", 3],
        ["GXFz3pZ94aQr2chV_fight3", 3],
        ["Hzc78X3TFPvMVnhb_fight3", 31],
    ];

    /// <summary>
    /// The exact replay of a fight's Meiko: the damage taken section's engine amount over the log's, over every row and over
    /// the auto attacks (the rows of an ability named Attack).
    /// </summary>
    [Theory]
    [MemberData(nameof(Cases))]
    public void A_Replays_Damage_Taken_Calibration(string fight, int player)
    {
        string slice = Path.Combine(TestPaths.RepositoryRoot, "data", "fights", $"{fight}_p{player}.raw.json");
        if (!File.Exists(slice))
        {
            output.WriteLine($"No {fight} slice in data/fights.");
            return;
        }
        var script = ReplayScript.FromJson(ReplayScriptBuilder.Build(File.ReadAllBytes(slice), player));
        var result = new ReplayDriver(ReplayDriver.CreateHero(script), script, new ReplayOptions { StopOnFirstFailure = false }).Run();
        var taken = HealthMeasure.From(result, null).Taken;
        var attacks = taken.Where(r => r.Name == "Attack").ToList();
        output.WriteLine($"{fight}: damage taken engine/log {taken.Sum(r => r.EngineAmount) / taken.Sum(r => r.LogAmount):F3}, " +
                         $"auto attacks {attacks.Sum(r => r.EngineAmount) / attacks.Sum(r => r.LogAmount):F3}");
        Assert.NotEmpty(taken);
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void A_Sim_Of_The_Fight_Is_Within_The_Logs_Numbers(string fight, int player)
    {
        string slice = Path.Combine(TestPaths.RepositoryRoot, "data", "fights", $"{fight}_p{player}.raw.json");
        string whole = Path.Combine(TestPaths.RepositoryRoot, "data", "fights", $"{fight}.raw.json");
        if (Environment.GetEnvironmentVariable("MEIKO_SIM") != "1" || !File.Exists(slice) || !File.Exists(whole))
        {
            output.WriteLine($"MEIKO_SIM is not 1 or there are no {fight} files in data/fights.");
            return;
        }
        var log = LogNumbers(File.ReadAllBytes(slice), player);
        var (_, sim) = Sim(File.ReadAllBytes(whole), player);
        output.WriteLine($"{fight}: seconds log {log.Seconds:F1} sim {sim.Seconds:F1}");
        output.WriteLine($"  DTPS / (L+X)        log {log.Dtps,9:F1}  sim {sim.Dtps,9:F1}  ratio {sim.Dtps / log.Dtps:F3}");
        output.WriteLine($"  external / (L+X-H)  log {log.NetDamage,9:F1}  sim {sim.NetDamage,9:F1}  ratio {sim.NetDamage / log.NetDamage:F3}");
        output.WriteLine($"  raw self-healing    log {log.SelfHealing,9:F1}  sim {sim.SelfHealing,9:F1}  ratio {sim.SelfHealing / log.SelfHealing:F3}");
        output.WriteLine($"  own absorbs / O     log {log.SelfAbsorbed,9:F1}  sim {sim.SelfAbsorbed,9:F1}  ratio {sim.SelfAbsorbed / log.SelfAbsorbed:F3}");
        output.WriteLine($"  DPS                 log {log.Dps,9:F1}  sim {sim.Dps,9:F1}  ratio {sim.Dps / log.Dps:F3}");
        foreach (int id in log.CastsPerMinute.Keys.Union(sim.CastsPerMinute.Keys).Order())
            output.WriteLine($"  {AbilityNames.GetValueOrDefault(id, id.ToString()),-28} casts a minute log {log.CastsPerMinute.GetValueOrDefault(id),6:F2}  sim {sim.CastsPerMinute.GetValueOrDefault(id),6:F2}");

        // The package's Checks on the decoded log fields: DTPS within 10% of L + X a second, external healing required within 15%
        // of L + X − H, raw self-healing and the own absorbs' amount within 15%, DPS within 5%, each defensive ability's casts a
        // minute within 20%.
        var failed = new List<string>();
        void Within(string what, double simValue, double logValue, double share)
        {
            if (Math.Abs(simValue / logValue - 1) > share) failed.Add($"{what} {simValue / logValue:F3}");
        }
        Within("external healing required", sim.NetDamage, log.NetDamage, 0.15);
        Within("DTPS", sim.Dtps, log.Dtps, 0.10);
        Within("self-healing", sim.SelfHealing, log.SelfHealing, 0.15);
        Within("self-absorbed", sim.SelfAbsorbed, log.SelfAbsorbed, 0.15);
        Within("DPS", sim.Dps, log.Dps, 0.05);
        foreach (var (id, name) in Defensives)
            Within($"{name} casts", sim.CastsPerMinute.GetValueOrDefault(id), log.CastsPerMinute.GetValueOrDefault(id), 0.20);
        Assert.True(failed.Count == 0, $"{fight}: {string.Join("; ", failed)}");
    }

    /// <summary>
    /// Training fights of the 7Zmfx9gq6HjvThzc fight 2 Meiko with the Tanking Dummy and with <c>enemy=pattern</c>, 500 fights
    /// of 300 s at 4 threads: the default list casts each defensive ability, and external healing required is lower than the
    /// same fight's with the defensive abilities' lines out of the list.
    /// </summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_Training_Fight_Casts_The_Defensives_And_Needs_Less_External_Healing(bool pattern)
    {
        string slice = Path.Combine(TestPaths.RepositoryRoot, "data", "fights", "7Zmfx9gq6HjvThzc_fight2_p3.raw.json");
        if (!File.Exists(slice))
        {
            output.WriteLine("No 7Zmfx9gq6HjvThzc_fight2_p3 slice in data/fights.");
            return;
        }
        using var doc = JsonDocument.Parse(File.ReadAllBytes(slice));
        var combatant = doc.RootElement.GetProperty("events").EnumerateArray()
            .First(e => e.GetProperty("type").ValueEquals("combatantinfo") && e.GetProperty("sourceID").GetInt32() == 3);
        var build = CharacterReader.FromCombatantInfo(System.Text.Json.Nodes.JsonNode.Parse(combatant.GetRawText())!.AsObject(), "Meiko", "Meiko");
        string actions = DefaultActionLists.Read("Meiko", DefaultActionLists.DefaultName)!;
        string[] defensiveLines = ["actions+=/twin_souls_bulwark", "actions+=/stone_shield", "actions+=/serenity,if=!legendary"];
        string without = string.Join('\n', actions.Split('\n').Where(l => !defensiveLines.Any(d => l.TrimStart().StartsWith(d))));

        (double External, Dictionary<int, double> Casts) Run(string list)
        {
            var casts = new ConcurrentDictionary<int, int>();
            var simulator = new MonteCarloSimulator(() =>
            {
                var hero = HeroImporter.Import(build);
                hero.OnCastCompleted += (ability, _, _) => casts.AddOrUpdate(ability.Id, 1, (_, n) => n + 1);
                return hero;
            }, AplParser.ParseScript(list));
            var fight = new FightOptions { IncomingDamage = true, EnemyPattern = pattern };
            var result = simulator.Run(SimTime.FromSeconds(300), Fights, 1, 1, Threads, fight: fight);
            return (result.MeanExternalHealingRequired!.Value, Defensives.ToDictionary(d => d.Id, d => casts.GetValueOrDefault(d.Id) / (double)result.Iterations));
        }

        var with = Run(actions);
        var bare = Run(without);
        output.WriteLine($"{(pattern ? "enemy=pattern" : "Tanking Dummy")}: external healing required {with.External:F1} with the defensives, {bare.External:F1} without");
        foreach (var (id, name) in Defensives) output.WriteLine($"  {name,-22} casts a fight {with.Casts[id],6:F2}  without {bare.Casts[id],6:F2}");
        Assert.All(Defensives, d => Assert.True(with.Casts[d.Id] > 0, $"{d.Name} is never cast"));
        Assert.True(with.External < bare.External);
    }
}
