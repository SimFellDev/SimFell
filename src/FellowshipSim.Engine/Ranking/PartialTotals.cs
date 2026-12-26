using FellowshipSim.Core.Import;

namespace FellowshipSim.Engine.Ranking;

internal sealed record PartialTotals(CombinationKeys Keys, IReadOnlyList<GearSlot> Slots, List<BagCandidate> Candidates)
{
    private readonly record struct CrossedPick(ulong Choices, int Legendaries);

    public PartialTotals Merge(KindOptions kind, int maxLegendaries, WornChoices worn, CancellationToken ct)
    {
        IReadOnlyList<GearSlot> slots = [.. Slots, .. kind.Slots];
        var merged = new CandidateTable(Keys, slots, worn, checked(Candidates.Count * kind.Picks.Count));
        foreach (var candidate in Candidates)
        {
            ct.ThrowIfCancellationRequested();
            var total = Keys.Of(candidate, Slots);
            var legendaries = total.Legendaries.Count;
            foreach (var pick in kind.Picks)
            {
                if (legendaries + pick.Key.Legendaries.Count > maxLegendaries) continue;
                merged.Add(total + pick.Key, candidate with { Choices = candidate.Choices | pick.Choices });
            }
        }
        return new(Keys, slots, merged.Candidates);
    }

    public List<BagCandidate> Cross(IEnumerable<KindOptions> kinds, int maxLegendaries, CancellationToken ct)
    {
        List<CrossedPick> crossed = [new(0, 0)];
        foreach (var kind in kinds)
        {
            crossed = [.. crossed.SelectMany(_ => kind.Picks, (c, p) => new CrossedPick(c.Choices | p.Choices, c.Legendaries + p.Key.Legendaries.Count))];
        }
        var candidates = new List<BagCandidate>(checked(Candidates.Count * crossed.Count));
        foreach (var candidate in Candidates)
        {
            ct.ThrowIfCancellationRequested();
            var legendaries = Keys.LegendariesOf(candidate, Slots);
            foreach (var pick in crossed)
            {
                if (legendaries + pick.Legendaries <= maxLegendaries) candidates.Add(candidate with { Choices = candidate.Choices | pick.Choices });
            }
        }
        return candidates;
    }
}
