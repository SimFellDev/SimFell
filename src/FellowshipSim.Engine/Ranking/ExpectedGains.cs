using FellowshipSim.Core.Import;

namespace FellowshipSim.Engine.Ranking;

public static class ExpectedGains
{
    private readonly record struct DropOutcome(double Gain, double Chance);

    public static IReadOnlyList<DungeonGain> Of(CharacterBuild worn, DungeonRun run, IReadOnlyList<string> dungeons, DropCandidates candidates, RankResult result,
        RankMeasure measure)
    {
        var gains = GainsOf(candidates, result, measure);
        var drops = new RunDrops(worn, run);
        return run.DropsItsDungeonsItems
            ? [.. dungeons.Select(d => OfRun(d, RunRewards.DungeonLevelTypes[d], [.. candidates.Items.Where(i => i.Dungeons.Contains(d))]))]
            : [.. RunRewards.Tables[run.League].LevelTypes.Select(t => OfRun(run.Title, t, candidates.Items))];

        DungeonGain OfRun(string name, LevelType levelType, IReadOnlyList<GearItem> items)
        {
            var rolls = run.Reward.RollsIn(levelType);
            var low = OfDrop(drops, items, GearRoll.Low, gains);
            var high = OfDrop(drops, items, GearRoll.High, gains);
            return new DungeonGain(name, rolls, (low.Gain * rolls.Low + high.Gain * rolls.High) / rolls.Total,
                1 - Math.Pow(1 - low.Chance, rolls.Low) * Math.Pow(1 - high.Chance, rolls.High), run.Offers(name));
        }
    }

    private static DropOutcome OfDrop(RunDrops drops, IReadOnlyList<GearItem> items, GearRoll roll, IReadOnlyDictionary<ItemDrop, double> gains)
    {
        var weights = drops.RarityWeights.Values.Sum();
        var (gain, chance) = (0.0, 0.0);
        foreach (var (rarity, weight) in drops.RarityWeights)
        {
            var dropped = items.Select(i => drops.Of(i, roll, rarity)).OfType<ItemDrop>().Select(d => gains.GetValueOrDefault(d)).ToList();
            if (dropped.Count == 0) continue;
            gain += weight / weights * dropped.Average();
            chance += weight / weights * dropped.Count(g => g > 0) / dropped.Count;
        }
        return new DropOutcome(gain, chance);
    }

    private static IReadOnlyDictionary<ItemDrop, double> GainsOf(DropCandidates candidates, RankResult result, RankMeasure measure)
    {
        var rows = result.Rows.ToDictionary(r => r.CandidateId!.Value);
        return candidates.Rows.Where(c => RankComparison.Verdict(measure, rows[c.Id], result.Base) > 0)
            .GroupBy(c => c.Drop).ToDictionary(g => g.Key, g => g.Max(c => RankComparison.Gain(measure, rows[c.Id], result.Base)));
    }
}
