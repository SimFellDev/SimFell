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

public static class HelenaTankFights
{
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

    public static readonly IReadOnlyDictionary<int, string> DamageAbilities = new Dictionary<int, string>
    {
        [ShieldSlam.AbilityId] = ShieldSlam.AbilityName,
        [Shockwave.AbilityId] = Shockwave.AbilityName,
        [ShieldThrow.AbilityId] = ShieldThrow.AbilityName,
        [PowerStrike.AbilityId] = PowerStrike.AbilityName,
        [MeasuredStrike.AbilityId] = MeasuredStrike.AbilityName,
    };

    public static readonly Dictionary<int, long> HitsByTier = new();

    private static bool Tracked(int id) => Defensives.ContainsKey(id) || DamageAbilities.ContainsKey(id);

    public sealed record Rates(double Seconds, double Dps, double Dtps, double NetDamage, double SelfHealing, double RawSelfHealing,
        double OwnAbsorbed, double OtherAbsorbed, IReadOnlyDictionary<int, double> CastsAMinute)
    {
        public override string ToString() =>
            $"{Seconds:F0} s: DPS {Dps:F0}, DTPS (L + X) {Dtps:F0}, net damage (L + X - H) {NetDamage:F0}, self-healing {SelfHealing:F0}, " +
            $"raw self-healing {RawSelfHealing:F0}, own absorbed (O) {OwnAbsorbed:F0}, others' absorbed (X) {OtherAbsorbed:F0}; casts a minute " +
            string.Join(", ", Defensives.Concat(DamageAbilities).Select(d => $"{d.Value} {CastsAMinute.GetValueOrDefault(d.Key):F2}"));
    }

    public static Rates Log(string slicePath, int player, bool amountIsHealth = false)
    {
        using var stream = File.OpenRead(slicePath);
        using var document = JsonDocument.Parse(stream, new JsonDocumentOptions { MaxDepth = 256 });
        var root = document.RootElement;
        var fight = root.GetProperty("fight");
        var seconds = (fight.GetProperty("endTime").GetDouble() - fight.GetProperty("startTime").GetDouble()) / 1000.0;
        var players = fight.GetProperty("friendlyPlayers").EnumerateArray().Select(p => p.GetInt32()).ToHashSet();
        var damage = 0.0;
        var loss = 0.0;
        var own = 0.0;
        var other = 0.0;
        var heals = 0.0;
        var rawHeals = 0.0;
        var casts = new Dictionary<int, double>();
        foreach (var logEvent in root.GetProperty("events").EnumerateArray())
        {
            var type = logEvent.GetProperty("type").GetString()!;
            var source = logEvent.TryGetProperty("sourceID", out var sourceElement) ? sourceElement.GetInt32() : -1;
            var target = logEvent.TryGetProperty("targetID", out var targetElement) ? targetElement.GetInt32() : -1;
            var ability = logEvent.TryGetProperty("abilityGameID", out var abilityElement) ? abilityElement.GetInt32() : 0;
            switch (type)
            {
                case "damage" when source == player && !players.Contains(target):
                    damage += logEvent.GetProperty("amount").GetDouble();
                    break;
                case "damage" when target == player && !players.Contains(source):
                    var hit = logEvent.GetProperty("amount").GetDouble();
                    var absorbedPart = logEvent.TryGetProperty("absorbed", out var absorbedElement) ? absorbedElement.GetDouble() : 0.0;
                    loss += amountIsHealth ? hit : Math.Max(hit - absorbedPart, 0.0);
                    break;
                case "absorbed" when target == player:
                    if (source == player) own += logEvent.GetProperty("amount").GetDouble();
                    else other += logEvent.GetProperty("amount").GetDouble();
                    break;
                case "heal" when source == player && target == player:
                    var healed = logEvent.GetProperty("amount").GetDouble();
                    heals += healed;
                    rawHeals += healed + (logEvent.TryGetProperty("overheal", out var overhealElement) ? overhealElement.GetDouble() : 0.0);
                    break;
                case "cast" when source == player && Tracked(ability):
                    casts[ability] = casts.GetValueOrDefault(ability) + 1;
                    break;
            }
        }
        return new Rates(seconds, damage / seconds, (loss + other) / seconds, (loss + other - heals) / seconds, heals / seconds,
            rawHeals / seconds, own / seconds, other / seconds, casts.ToDictionary(c => c.Key, c => c.Value / seconds * 60.0));
    }

    public static double LogUnmitigatedDtps(string slicePath, int player)
    {
        using var stream = File.OpenRead(slicePath);
        using var document = JsonDocument.Parse(stream, new JsonDocumentOptions { MaxDepth = 256 });
        var root = document.RootElement;
        var fight = root.GetProperty("fight");
        var seconds = (fight.GetProperty("endTime").GetDouble() - fight.GetProperty("startTime").GetDouble()) / 1000.0;
        var players = fight.GetProperty("friendlyPlayers").EnumerateArray().Select(p => p.GetInt32()).ToHashSet();
        var sums = new Dictionary<int, UnmitigatedHitTally>();
        foreach (var logEvent in root.GetProperty("events").EnumerateArray())
        {
            if (logEvent.GetProperty("type").GetString() != "damage") continue;
            if (!logEvent.TryGetProperty("targetID", out var targetElement) || targetElement.GetInt32() != player) continue;
            if (!logEvent.TryGetProperty("sourceID", out var sourceElement) || players.Contains(sourceElement.GetInt32())) continue;
            var ability = logEvent.TryGetProperty("abilityGameID", out var abilityElement) ? abilityElement.GetInt32() : 0;
            var row = sums.GetValueOrDefault(ability);
            if (logEvent.TryGetProperty("unmitigatedAmount", out var unmitigatedElement) && unmitigatedElement.GetDouble() > 0) row = new(row.Sum + unmitigatedElement.GetDouble(), row.Landed + 1, row.Avoided);
            else row = new(row.Sum, row.Landed, row.Avoided + 1);
            sums[ability] = row;
        }
        var total = sums.Values.Sum(r => r.Sum + (r.Landed > 0 ? r.Avoided * r.Sum / r.Landed : 0.0));
        return total / seconds;
    }

    public static HelenaTankSim Sim(string wholeFightPath, int player, string actions, int iterations, int threads)
    {
        var raw = File.ReadAllBytes(wholeFightPath);
        var build = Build(raw, player);
        var simSettings = new SimSettings(iterations, 0, DegreeOfParallelism: threads, IncomingDamage: true);
        var profile = SimProfile.FromFight(new SimcProfile(build, actions), simSettings, raw, player);
        var dungeon = profile.Settings.Dungeon!;
        var (simulator, casts) = Simulator(build, actions);
        var result = simulator.Run(SimTime.FromSeconds(dungeon.TimeLimitSeconds), iterations, 1, 1, threads,
            fight: profile.Settings.FightFor(profile.Profile));
        return new HelenaTankSim(RatesOf(result, casts), result);
    }

    public static Rates Training(string wholeFightPath, int player, string actions, int iterations, int threads)
    {
        var build = Build(File.ReadAllBytes(wholeFightPath), player);
        var (simulator, casts) = Simulator(build, actions);
        var options = new FightOptions { IncomingDamage = true };
        return RatesOf(simulator.Run(SimTime.FromSeconds(300), iterations, 1, 1, threads, fight: options), casts);
    }

    public static CharacterBuild Build(byte[] raw, int player) => CharacterReader.FromCombatantInfo(CombatantInfo(raw, player), "Helena", "Helena");

    private readonly record struct SimulatorRun(MonteCarloSimulator Simulator, Dictionary<int, long> Casts);

    private static SimulatorRun Simulator(CharacterBuild build, string actions)
    {
        var casts = new Dictionary<int, long>();
        var simulator = new MonteCarloSimulator(() =>
        {
            var hero = HeroImporter.Import(build);
            if (hero is Core.Heroes.Helena.Helena helena)
            {
                hero.OnIncomingHit += (_, _) =>
                {
                    var tier = Core.Heroes.Helena.Helena.ToughnessTier(helena.ToughnessShare);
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
        return new(simulator, casts);
    }

    private static Rates RatesOf(MonteCarloResult result, Dictionary<int, long> casts)
    {
        var seconds = result.DurationSeconds * result.Iterations;
        var healing = result.Healing ?? [];
        var dtps = result.MeanDtps ?? 0;
        return new Rates(result.DurationSeconds, result.MeanDps, dtps, result.MeanExternalHealingRequired ?? 0,
            healing.Sum(h => h.HeroAmount) / result.DurationSeconds, healing.Sum(h => h.HeroAmount + h.HeroOverheal) / result.DurationSeconds,
            healing.Sum(h => h.Absorbed) / result.DurationSeconds, 0, casts.ToDictionary(c => c.Key, c => c.Value / seconds * 60.0));
    }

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
