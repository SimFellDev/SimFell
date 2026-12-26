using FellowshipSim.Core.Import;

namespace FellowshipSim.Engine.Ranking;

public static class BagCombinations
{
    public const long CombinationLimit = 10_000_000;

    public static long Count(BagSelection selection)
    {
        var ways = new UInt128[Math.Clamp(selection.MaxLegendaries, 0, GearSlots.All.Count) + 1];
        ways[0] = 1;
        foreach (var kind in KindOptions.Of(selection, new CombinationKeys(selection, armorCounts: false, capacityCounts: false)))
        {
            var next = new UInt128[ways.Length];
            foreach (var picks in kind.Picks.GroupBy(p => p.Key.Legendaries.Count))
            {
                var count = (UInt128)picks.Count();
                for (var worn = 0; worn + picks.Key < next.Length; worn++)
                {
                    next[worn + picks.Key] = UInt128.Min(next[worn + picks.Key] + ways[worn] * count, long.MaxValue);
                }
            }
            ways = next;
        }
        return (long)UInt128.Min(ways.Aggregate(UInt128.Zero, (sum, count) => sum + count), long.MaxValue);
    }

    public static IReadOnlyList<BagCandidate> Distinct(BagSelection selection, bool armorCounts, CancellationToken ct = default)
    {
        foreach (var (slot, pieces) in selection.Options)
        {
            if (pieces.Count > BagCandidate.MostOptions)
                throw new SimEngineException($"{GearSlots.Key(slot)} has {pieces.Count} options, and a slot has at most {BagCandidate.MostOptions}");
        }
        var count = Count(selection);
        if (count > CombinationLimit) throw new SimEngineException($"The bag has {count:N0} combinations, and the limit is {CombinationLimit:N0}");

        var keys = new CombinationKeys(selection, armorCounts);
        var kinds = KindOptions.Of(selection, keys).ToLookup(k => k.EachPickHasItsOwnIdentity);
        var worn = new WornChoices(selection);
        var totals = new PartialTotals(keys, [], [new BagCandidate(0, 1)]);
        foreach (var kind in kinds[false]) totals = totals.Merge(kind, selection.MaxLegendaries, worn, ct);
        return totals.Cross(kinds[true], selection.MaxLegendaries, ct);
    }
}
