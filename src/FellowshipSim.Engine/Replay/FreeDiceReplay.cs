using System.Diagnostics;

namespace FellowshipSim.Engine.Replay;

public sealed record FreeDiceAbility(
    int Id, string Name,
    double LogDamage, int LogHits, int LogCrits,
    double EngineMean, double Engine5, double Engine95, double EngineHits, double EngineCrits);

public static class FreeDiceReplay
{
    public const double RangeLow = 0.05, RangeHigh = 0.95;

    public sealed record Result(
        string PlayerName, string FightName, double LogDamage, IReadOnlyList<double> EngineTotals,
        double MeanForcedCasts, TimeSpan Elapsed, IReadOnlyList<FreeDiceAbility> Abilities, RunSeed Seed, IncomingOutcomes? ExpectedOutcomes = null)
    {
        public double Mean => EngineTotals.Average();
        public double StdDev => Math.Sqrt(EngineTotals.Sum(t => (t - Mean) * (t - Mean)) / Math.Max(1, EngineTotals.Count - 1));
        public double Percentile(double fraction) => FreeDiceReplay.Percentile(EngineTotals, fraction);

        public double LogPercentile => EngineTotals.Count(t => t < LogDamage) / (double)EngineTotals.Count;

        public FreeDiceSummary ToSummary() =>
            new(EngineTotals.Count, LogDamage, Mean, Percentile(RangeLow), Percentile(RangeHigh), LogPercentile, DateTime.UtcNow);

        public override string ToString() =>
            $"{PlayerName} - {FightName}: {EngineTotals.Count} runs in {Elapsed.TotalSeconds:F1}s " +
            $"({Elapsed.TotalMilliseconds / EngineTotals.Count:F0} ms/run)\n" +
            $"  log damage    {LogDamage,12:N0}\n" +
            $"  engine mean   {Mean,12:N0}  ({Mean / LogDamage:P1} of log)\n" +
            $"  engine stddev {StdDev,12:N0}  ({StdDev / Mean:P1})\n" +
            $"  engine 5-95%  {Percentile(RangeLow),12:N0} - {Percentile(RangeHigh):N0}\n" +
            $"  log sits at the {LogPercentile:P0} point of the engine's runs\n" +
            $"  casts forced to follow the log (engine short of resources): {MeanForcedCasts:F1} per run";
    }

    private sealed class Tally
    {
        public string Name = "";
        public double Damage;
        public int Hits;
        public int Crits;
    }

    public static Result Run(ReplayScript script, int iterations, RunSeed? seed = null, int? maxThreads = null)
    {
        var seeds = seed is { } given ? FightSeeds.Of(given) : FightSeeds.New();
        var totals = new double[iterations];
        var forced = new int[iterations];
        var perRun = new Dictionary<int, Tally>[iterations];
        var outcomes = new IncomingOutcomes[iterations];
        var clock = Stopwatch.StartNew();
        _ = ReplayDriver.CreateHero(script);
        Parallel.For(0, iterations, new ParallelOptions { MaxDegreeOfParallelism = maxThreads ?? -1 }, i =>
        {
            var hero = ReplayDriver.CreateHero(script);
            var tallies = new Dictionary<int, Tally>();
            hero.OnDamageDealt += (in dmg) =>
            {
                if (!tallies.TryGetValue(dmg.AbilityId, out var tally)) tallies[dmg.AbilityId] = tally = new Tally { Name = dmg.AbilityName };
                tally.Damage += dmg.Amount;
                tally.Hits++;
                if (dmg.IsCrit) tally.Crits++;
            };
            var options = new ReplayOptions { FreeDiceSeed = seeds[i], StopOnFirstFailure = false, ForceCasts = true };
            var result = new ReplayDriver(hero, script, options).Run();
            totals[i] = result.EngineTotalDamage;
            forced[i] = result.ForcedCasts.Count;
            outcomes[i] = result.ExpectedOutcomes;
            perRun[i] = tallies;
        });
        clock.Stop();
        var logDamage = script.Observations.Damage.Sum(d => d.TotalAmount);
        return new Result(script.Player.Name, script.FightName, logDamage, totals, forced.Average(), clock.Elapsed,
            Abilities(script, perRun), seeds.Run, outcomes.Aggregate(IncomingOutcomes.None, (sum, o) => sum.Add(o)).Scale(1.0 / Math.Max(1, iterations)));
    }

    private static List<FreeDiceAbility> Abilities(ReplayScript script, Dictionary<int, Tally>[] perRun)
    {
        var log = script.Observations.Damage.GroupBy(d => d.AbilityId).ToDictionary(g => g.Key, g => g.ToList());
        var ids = log.Keys.Union(perRun.SelectMany(r => r.Keys)).ToList();
        var runs = perRun.Length;
        var rows = new List<FreeDiceAbility>();
        foreach (var id in ids)
        {
            var hits = log.GetValueOrDefault(id) ?? [];
            var engine = perRun.Select(r => r.GetValueOrDefault(id)).ToList();
            var damage = engine.Select(t => t?.Damage ?? 0.0).ToList();
            var name = hits.FirstOrDefault()?.AbilityName ?? engine.FirstOrDefault(t => t != null)?.Name ?? id.ToString();
            rows.Add(new FreeDiceAbility(id, name,
                hits.Sum(h => h.TotalAmount), hits.Count, hits.Count(h => h.Crit),
                damage.Average(), Percentile(damage, RangeLow), Percentile(damage, RangeHigh),
                engine.Sum(t => t?.Hits ?? 0) / (double)runs, engine.Sum(t => t?.Crits ?? 0) / (double)runs));
        }
        return rows.OrderByDescending(r => Math.Max(r.LogDamage, r.EngineMean)).ToList();
    }

    private static double Percentile(IReadOnlyList<double> values, double fraction)
    {
        var sorted = values.OrderBy(t => t).ToList();
        return sorted[(int)Math.Clamp(Math.Round(fraction * (sorted.Count - 1)), 0, sorted.Count - 1)];
    }
}
