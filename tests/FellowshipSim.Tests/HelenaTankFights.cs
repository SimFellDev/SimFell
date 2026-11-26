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
        [Bash.AbilityId] = Bash.AbilityName,
    };

    /// <summary>The damage abilities whose casts a minute a DPS difference is read against, by ability ID.</summary>
    public static readonly IReadOnlyDictionary<int, string> DamageAbilities = new Dictionary<int, string>
    {
        [ShieldSlam.AbilityId] = ShieldSlam.AbilityName,
        [Shockwave.AbilityId] = Shockwave.AbilityName,
        [ShieldThrow.AbilityId] = ShieldThrow.AbilityName,
        [PowerStrike.AbilityId] = PowerStrike.AbilityName,
        [MeasuredStrike.AbilityId] = MeasuredStrike.AbilityName,
    };

    /// <summary>The landed hits of the last sims by Helena's Toughness tier at the hit; cleared by the caller.</summary>
    public static readonly Dictionary<int, long> HitsByTier = new();

    private static bool Tracked(int id) => Defensives.ContainsKey(id) || DamageAbilities.ContainsKey(id);

    /// <summary>
    /// A tank's rates a second and its casts a minute by ability ID. <see cref="Dtps"/> is L + X (the log's health loss Σ
    /// max(amount − absorbed, 0), or Σ amount with <c>amountIsHealth</c>, and the part other players' absorbs took), <see cref="NetDamage"/> L + X − H (H the hero's
    /// own heals' amount), <see cref="RawSelfHealing"/> the own heals' amount + overheal, and <see cref="OwnAbsorbed"/> O, the
    /// part the hero's own absorbs took. In a sim X is 0, <see cref="Dtps"/> is <c>MeanDtps</c> and
    /// <see cref="NetDamage"/> external healing required.
    /// </summary>
    public sealed record Rates(double Seconds, double Dps, double Dtps, double NetDamage, double SelfHealing, double RawSelfHealing,
        double OwnAbsorbed, double OtherAbsorbed, IReadOnlyDictionary<int, double> CastsAMinute)
    {
        public override string ToString() =>
            $"{Seconds:F0} s: DPS {Dps:F0}, DTPS (L + X) {Dtps:F0}, net damage (L + X - H) {NetDamage:F0}, self-healing {SelfHealing:F0}, " +
            $"raw self-healing {RawSelfHealing:F0}, own absorbed (O) {OwnAbsorbed:F0}, others' absorbed (X) {OtherAbsorbed:F0}; casts a minute " +
            string.Join(", ", Defensives.Concat(DamageAbilities).Select(d => $"{d.Value} {CastsAMinute.GetValueOrDefault(d.Key):F2}"));
    }

    /// <summary>The log's rates (<see cref="Rates"/>) of player <paramref name="player"/> in a slice file.</summary>
    public static Rates Log(string slicePath, int player, bool amountIsHealth = false)
    {
        using var stream = File.OpenRead(slicePath);
        using var document = JsonDocument.Parse(stream, new JsonDocumentOptions { MaxDepth = 256 });
        var root = document.RootElement;
        var fight = root.GetProperty("fight");
        double seconds = (fight.GetProperty("endTime").GetDouble() - fight.GetProperty("startTime").GetDouble()) / 1000.0;
        var players = fight.GetProperty("friendlyPlayers").EnumerateArray().Select(p => p.GetInt32()).ToHashSet();
        double damage = 0, loss = 0, own = 0, other = 0, heals = 0, rawHeals = 0;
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
                    // L: health settles at before − max(amount − absorbed, 0), the absorb restoring min(absorbed, amount);
                    // with amountIsHealth, Σ amount.
                    double hit = e.GetProperty("amount").GetDouble();
                    double absorbedPart = e.TryGetProperty("absorbed", out var ab) ? ab.GetDouble() : 0.0;
                    loss += amountIsHealth ? hit : Math.Max(hit - absorbedPart, 0.0);
                    break;
                case "absorbed" when target == player:
                    if (source == player) own += e.GetProperty("amount").GetDouble();
                    else other += e.GetProperty("amount").GetDouble();
                    break;
                case "heal" when source == player && target == player:
                    double healed = e.GetProperty("amount").GetDouble();
                    heals += healed;
                    rawHeals += healed + (e.TryGetProperty("overheal", out var o) ? o.GetDouble() : 0.0);
                    break;
                case "cast" when source == player && Tracked(ability):
                    casts[ability] = casts.GetValueOrDefault(ability) + 1;
                    break;
            }
        }
        return new Rates(seconds, damage / seconds, (loss + other) / seconds, (loss + other - heals) / seconds, heals / seconds,
            rawHeals / seconds, own / seconds, other / seconds, casts.ToDictionary(c => c.Key, c => c.Value / seconds * 60.0));
    }

    /// <summary>
    /// The log's unmitigated damage taken a second of player <paramref name="player"/>: each enemy hit's
    /// <c>unmitigatedAmount</c>, and an avoided hit (no <c>unmitigatedAmount</c>) at its ability's mean (WP20's rule).
    /// </summary>
    public static double LogUnmitigatedDtps(string slicePath, int player)
    {
        using var stream = File.OpenRead(slicePath);
        using var document = JsonDocument.Parse(stream, new JsonDocumentOptions { MaxDepth = 256 });
        var root = document.RootElement;
        var fight = root.GetProperty("fight");
        double seconds = (fight.GetProperty("endTime").GetDouble() - fight.GetProperty("startTime").GetDouble()) / 1000.0;
        var players = fight.GetProperty("friendlyPlayers").EnumerateArray().Select(p => p.GetInt32()).ToHashSet();
        var sums = new Dictionary<int, (double Sum, int Hits, int Avoided)>();
        foreach (var e in root.GetProperty("events").EnumerateArray())
        {
            if (e.GetProperty("type").GetString() != "damage") continue;
            if (!e.TryGetProperty("targetID", out var t) || t.GetInt32() != player) continue;
            if (!e.TryGetProperty("sourceID", out var s) || players.Contains(s.GetInt32())) continue;
            int ability = e.TryGetProperty("abilityGameID", out var a) ? a.GetInt32() : 0;
            var row = sums.GetValueOrDefault(ability);
            if (e.TryGetProperty("unmitigatedAmount", out var u) && u.GetDouble() > 0) row = (row.Sum + u.GetDouble(), row.Hits + 1, row.Avoided);
            else row = (row.Sum, row.Hits, row.Avoided + 1);
            sums[ability] = row;
        }
        double total = sums.Values.Sum(r => r.Sum + (r.Hits > 0 ? r.Avoided * r.Sum / r.Hits : 0.0));
        return total / seconds;
    }

    /// <summary>
    /// A sim of the whole-fight file <paramref name="wholeFightPath"/> with player <paramref name="player"/>'s build as the hero,
    /// casting <paramref name="actions"/>, <paramref name="iterations"/> fights at <paramref name="threads"/> threads, and its
    /// rates (<see cref="Rates"/>).
    /// </summary>
    public static (Rates Rates, MonteCarloResult Result) Sim(string wholeFightPath, int player, string actions, int iterations, int threads)
    {
        byte[] raw = File.ReadAllBytes(wholeFightPath);
        var build = Build(raw, player);
        var simSettings = new SimSettings(iterations, 0, DegreeOfParallelism: threads, IncomingDamage: true);
        var profile = SimProfile.FromFight(new SimcProfile(build, actions), simSettings, raw, player);
        var dungeon = profile.Settings.Dungeon!;
        var (simulator, casts) = Simulator(build, actions);
        var result = simulator.Run(SimTime.FromSeconds(dungeon.TimeLimitSeconds), iterations, 1, 1, threads,
            fight: profile.Settings.FightFor(profile.Profile));
        return (RatesOf(result, casts), result);
    }

    /// <summary>
    /// A training fight of 300 s of player <paramref name="player"/>'s build in <paramref name="wholeFightPath"/> with
    /// <c>incoming_damage=true</c>: the Tanking Dummy, or with <paramref name="pattern"/> <c>enemy=pattern</c>; its rates.
    /// </summary>
    public static Rates Training(string wholeFightPath, int player, string actions, bool pattern, int iterations, int threads)
    {
        var build = Build(File.ReadAllBytes(wholeFightPath), player);
        var (simulator, casts) = Simulator(build, actions);
        var options = new FightOptions { IncomingDamage = true, EnemyPattern = pattern };
        return RatesOf(simulator.Run(SimTime.FromSeconds(300), iterations, 1, 1, threads, fight: options), casts);
    }

    /// <summary>Player <paramref name="player"/>'s build from its <c>combatantinfo</c>.</summary>
    public static CharacterBuild Build(byte[] raw, int player) => CharacterReader.FromCombatantInfo(CombatantInfo(raw, player), "Helena", "Helena");

    private static (MonteCarloSimulator Simulator, Dictionary<int, long> Casts) Simulator(CharacterBuild build, string actions)
    {
        var casts = new Dictionary<int, long>();
        var simulator = new MonteCarloSimulator(() =>
        {
            var hero = HeroImporter.Import(build);
            if (hero is Core.Heroes.Helena.Helena helena)
            {
                hero.OnIncomingHit += (_, _) =>
                {
                    int tier = Core.Heroes.Helena.Helena.ToughnessTier(helena.ToughnessShare);
                    lock (HitsByTier) HitsByTier[tier] = HitsByTier.GetValueOrDefault(tier) + 1;
                };
            }
            hero.OnCastCompleted += (ability, _, _) =>
            {
                if (!Tracked(ability.Id)) return;
                lock (casts) casts[ability.Id] = casts.GetValueOrDefault(ability.Id) + 1;
            };
            return hero;
        }, AplParser.ParseScript(actions));
        return (simulator, casts);
    }

    private static Rates RatesOf(MonteCarloResult result, Dictionary<int, long> casts)
    {
        double seconds = result.DurationSeconds * result.Iterations;
        var healing = result.Healing ?? [];
        double dtps = result.MeanDtps ?? 0;
        return new Rates(result.DurationSeconds, result.MeanDps, dtps, result.MeanExternalHealingRequired ?? 0,
            healing.Sum(h => h.HeroAmount) / result.DurationSeconds, healing.Sum(h => h.HeroAmount + h.HeroOverheal) / result.DurationSeconds,
            healing.Sum(h => h.Absorbed) / result.DurationSeconds, 0, casts.ToDictionary(c => c.Key, c => c.Value / seconds * 60.0));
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
