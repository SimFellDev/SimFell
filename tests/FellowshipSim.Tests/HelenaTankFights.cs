using System.Text.Json;
using System.Text.Json.Nodes;
using FellowshipSim.Core.APL;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Heroes.Helena.Abilities;
using FellowshipSim.Core.Import;
using FellowshipSim.Engine;
using FellowshipSim.Engine.Replay;

namespace FellowshipSim.Tests;

/// <summary>
/// A Helena tank's numbers a second in a logged fight and in a sim of that fight: the fight's dungeon and party
/// (<see cref="SimProfile.FromFight"/>), Helena's <c>combatantinfo</c> build, <c>incoming_damage=true</c>.
/// </summary>
public static class HelenaTankFights
{
    /// <summary>The defensive abilities whose casts a minute the check compares, by ability ID.</summary>
    public static readonly IReadOnlyDictionary<int, string> Defensives = new Dictionary<int, string>
    {
        [ShieldsUp.AbilityId] = ShieldsUp.AbilityName,
        [IronWall.AbilityId] = IronWall.AbilityName,
        [HoldTheLine.AbilityId] = HoldTheLine.AbilityName,
        [GrandMelee.AbilityId] = GrandMelee.AbilityName,
        [Siegebreaker.AbilityId] = Siegebreaker.AbilityName,
        [SweepingStrike.AbilityId] = SweepingStrike.AbilityName,
        [Taunt.AbilityId] = Taunt.AbilityName,
    };

    /// <summary>A tank's rates a second, and its casts a minute by ability ID.</summary>
    public sealed record Rates(double Seconds, double Dps, double Dtps, double HealthLoss, double NetDamage, double SelfHealing,
        double OwnAbsorbed, double OtherAbsorbed, IReadOnlyDictionary<int, double> CastsAMinute)
    {
        public override string ToString() =>
            $"{Seconds:F0} s: DPS {Dps:F0}, DTPS (amount + others' absorbs) {Dtps:F0}, health loss {HealthLoss:F0}, net damage {NetDamage:F0}, " +
            $"self-healing {SelfHealing:F0}, own absorbed {OwnAbsorbed:F0}, others' absorbed {OtherAbsorbed:F0}; casts a minute " +
            string.Join(", ", Defensives.Select(d => $"{d.Value} {CastsAMinute.GetValueOrDefault(d.Key):F2}"));
    }

    /// <summary>
    /// The log's rates of player <paramref name="player"/> in a slice file: DPS (the hero's damage on enemies), DTPS (the
    /// hits' <c>amount</c> plus the amount other players' absorbs took), the health loss (Σ amount − Σ min(absorbed, amount)
    /// + other players' absorbs), net damage (the health loss less the hero's own heals on itself), the hero's self-healing,
    /// the hero's absorbs' amount, and the casts a minute of <see cref="Defensives"/>.
    /// </summary>
    public static Rates Log(string slicePath, int player)
    {
        using var stream = File.OpenRead(slicePath);
        using var document = JsonDocument.Parse(stream, new JsonDocumentOptions { MaxDepth = 256 });
        var root = document.RootElement;
        var fight = root.GetProperty("fight");
        double seconds = (fight.GetProperty("endTime").GetDouble() - fight.GetProperty("startTime").GetDouble()) / 1000.0;
        var players = fight.GetProperty("friendlyPlayers").EnumerateArray().Select(p => p.GetInt32()).ToHashSet();
        double damage = 0, amount = 0, restored = 0, own = 0, other = 0, heals = 0;
        var casts = new Dictionary<int, double>();
        foreach (var e in root.GetProperty("events").EnumerateArray())
        {
            string type = e.GetProperty("type").GetString()!;
            int source = e.TryGetProperty("sourceID", out var s) ? s.GetInt32() : -1;
            int target = e.TryGetProperty("targetID", out var t) ? t.GetInt32() : -1;
            int ability = e.TryGetProperty("abilityGameID", out var a) ? a.GetInt32() : 0;
            switch (type)
            {
                case "damage" when source == player && !players.Contains(target):
                    damage += e.GetProperty("amount").GetDouble();
                    break;
                case "damage" when target == player && !players.Contains(source):
                    double hit = e.GetProperty("amount").GetDouble();
                    amount += hit;
                    restored += Math.Min(e.TryGetProperty("absorbed", out var ab) ? ab.GetDouble() : 0.0, hit);
                    break;
                case "absorbed" when target == player:
                    if (source == player) own += e.GetProperty("amount").GetDouble();
                    else other += e.GetProperty("amount").GetDouble();
                    break;
                case "heal" when source == player && target == player:
                    heals += e.GetProperty("amount").GetDouble();
                    break;
                case "cast" when source == player && Defensives.ContainsKey(ability):
                    casts[ability] = casts.GetValueOrDefault(ability) + 1;
                    break;
            }
        }
        double loss = amount - restored + other;
        return new Rates(seconds, damage / seconds, (amount + other) / seconds, loss / seconds, (loss - heals) / seconds, heals / seconds,
            own / seconds, other / seconds, casts.ToDictionary(c => c.Key, c => c.Value / seconds * 60.0));
    }

    /// <summary>
    /// A sim of the whole-fight file <paramref name="wholeFightPath"/> with player <paramref name="player"/>'s build as the hero,
    /// casting <paramref name="actions"/>, <paramref name="iterations"/> fights at <paramref name="threads"/> threads, and its
    /// rates: DPS, DTPS (the hero's damage taken amount), net damage (external healing required), the hero's heals on itself
    /// and its absorbs' amount, and the casts a minute of <see cref="Defensives"/>.
    /// </summary>
    public static (Rates Rates, MonteCarloResult Result) Sim(string wholeFightPath, int player, string actions, int iterations, int threads,
        Func<SimSettings, SimSettings>? settings = null)
    {
        byte[] raw = File.ReadAllBytes(wholeFightPath);
        var build = CharacterReader.FromCombatantInfo(CombatantInfo(raw, player), "Helena", "Helena");
        var simSettings = new SimSettings(iterations, 0, DegreeOfParallelism: threads, IncomingDamage: true);
        if (settings != null) simSettings = settings(simSettings);
        var profile = SimProfile.FromFight(new SimcProfile(build, actions), simSettings, raw, player);
        var dungeon = profile.Settings.Dungeon!;
        var casts = new Dictionary<int, long>();
        var simulator = new MonteCarloSimulator(() =>
        {
            var hero = HeroImporter.Import(build);
            hero.OnCastCompleted += (ability, _, _) =>
            {
                if (!Defensives.ContainsKey(ability.Id)) return;
                lock (casts) casts[ability.Id] = casts.GetValueOrDefault(ability.Id) + 1;
            };
            return hero;
        }, AplParser.ParseScript(actions));
        var result = simulator.Run(SimTime.FromSeconds(dungeon.TimeLimitSeconds), iterations, 1, 1, threads,
            fight: profile.Settings.FightFor(profile.Profile));
        double seconds = result.DurationSeconds * result.Iterations;
        var healing = result.Healing ?? [];
        double selfHealing = healing.Sum(h => h.HeroAmount);
        double absorbed = healing.Sum(h => h.Absorbed);
        double dtps = result.MeanDtps ?? 0;
        var rates = new Rates(result.DurationSeconds, result.MeanDps, dtps, dtps, result.MeanExternalHealingRequired ?? 0,
            selfHealing / result.DurationSeconds, absorbed / result.DurationSeconds, 0,
            casts.ToDictionary(c => c.Key, c => c.Value / seconds * 60.0));
        return (rates, result);
    }

    /// <summary>
    /// A training fight of 300 s of player <paramref name="player"/>'s build in <paramref name="wholeFightPath"/> with
    /// <c>incoming_damage=true</c>: the Tanking Dummy, or with <paramref name="pattern"/> <c>enemy=pattern</c>; its rates.
    /// </summary>
    public static Rates Training(string wholeFightPath, int player, string actions, bool pattern, int iterations, int threads)
    {
        byte[] raw = File.ReadAllBytes(wholeFightPath);
        var build = CharacterReader.FromCombatantInfo(CombatantInfo(raw, player), "Helena", "Helena");
        var casts = new Dictionary<int, long>();
        var simulator = new MonteCarloSimulator(() =>
        {
            var hero = HeroImporter.Import(build);
            hero.OnCastCompleted += (ability, _, _) =>
            {
                if (!Defensives.ContainsKey(ability.Id)) return;
                lock (casts) casts[ability.Id] = casts.GetValueOrDefault(ability.Id) + 1;
            };
            return hero;
        }, AplParser.ParseScript(actions));
        var options = new FightOptions { IncomingDamage = true, EnemyPattern = pattern };
        var result = simulator.Run(SimTime.FromSeconds(300), iterations, 1, 1, threads, fight: options);
        double seconds = result.DurationSeconds * result.Iterations;
        var healing = result.Healing ?? [];
        double dtps = result.MeanDtps ?? 0;
        return new Rates(result.DurationSeconds, result.MeanDps, dtps, dtps, result.MeanExternalHealingRequired ?? 0,
            healing.Sum(h => h.HeroAmount) / result.DurationSeconds, healing.Sum(h => h.Absorbed) / result.DurationSeconds, 0,
            casts.ToDictionary(c => c.Key, c => c.Value / seconds * 60.0));
    }

    /// <summary>The <c>combatantinfo</c> event of the player with actor ID <paramref name="actorId"/>.</summary>
    private static JsonObject CombatantInfo(byte[] raw, int actorId)
    {
        JsonObject? info = null;
        var head = RawFightHead.Read(raw);
        RawEvents.ForEach(raw, head.EventsStart, (in RawEvent e) =>
        {
            if (info != null || e.Type != RawEventType.CombatantInfo || e.SourceId != actorId) return;
            info = JsonNode.Parse(raw.AsSpan(e.Start, e.Length))!.AsObject();
        });
        return info ?? throw new ArgumentException($"no combatantinfo of actor {actorId}");
    }
}
