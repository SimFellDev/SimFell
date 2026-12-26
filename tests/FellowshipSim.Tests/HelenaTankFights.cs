using System.Text.Json.Nodes;
using FellowshipSim.Core.APL;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Heroes.Helena.Abilities;
using FellowshipSim.Core.Import;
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

    private static bool Tracked(int id) => Defensives.ContainsKey(id) || DamageAbilities.ContainsKey(id);

    public sealed record Rates(double Seconds, double Dps, double Dtps, double NetDamage, double SelfHealing, double RawSelfHealing,
        double OwnAbsorbed, double OtherAbsorbed, IReadOnlyDictionary<int, double> CastsAMinute)
    {
        public override string ToString() =>
            $"{Seconds:F0} s: DPS {Dps:F0}, DTPS (L + X) {Dtps:F0}, net damage (L + X - H) {NetDamage:F0}, self-healing {SelfHealing:F0}, " +
            $"raw self-healing {RawSelfHealing:F0}, own absorbed (O) {OwnAbsorbed:F0}, others' absorbed (X) {OtherAbsorbed:F0}; casts a minute " +
            string.Join(", ", Defensives.Concat(DamageAbilities).Select(d => $"{d.Value} {CastsAMinute.GetValueOrDefault(d.Key):F2}"));
    }

    public static Rates Training(string wholeFightPath, int player, string actions, int iterations, int threads)
    {
        var build = Build(File.ReadAllBytes(wholeFightPath), player);
        var (simulator, casts) = Simulator(build, actions);
        var options = new FightOptions { IncomingDamage = true };
        return RatesOf(simulator.Run(SimTime.FromSeconds(300), iterations, 1, FightSeeds.Of(1), threads, fight: options), casts);
    }

    public static CharacterBuild Build(byte[] raw, int player) => CharacterReader.FromCombatantInfo(CombatantInfo(raw, player), "Helena", "Helena");

    private readonly record struct SimulatorRun(MonteCarloSimulator Simulator, Dictionary<int, long> Casts);

    private static SimulatorRun Simulator(CharacterBuild build, string actions)
    {
        var casts = new Dictionary<int, long>();
        var simulator = new MonteCarloSimulator(() =>
        {
            var hero = HeroImporter.Import(build);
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
