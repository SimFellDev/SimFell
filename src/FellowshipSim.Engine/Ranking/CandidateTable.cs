using System.Numerics;
using System.Runtime.InteropServices;
using FellowshipSim.Core.Import;

namespace FellowshipSim.Engine.Ranking;

internal sealed class CandidateTable(CombinationKeys keys, IReadOnlyList<GearSlot> slots, WornChoices worn, int mostCandidates)
{
    private readonly int[] _numbers = new int[BitOperations.RoundUpToPowerOf2((uint)(mostCandidates + mostCandidates / 2 + 1))];
    private readonly int[] _hashes = new int[mostCandidates];

    public List<BagCandidate> Candidates { get; } = new(mostCandidates);

    public void Add(CombinationKey key, BagCandidate candidate)
    {
        var hash = HashCode.Combine(key);
        var last = _numbers.Length - 1;
        for (var place = hash & last;; place = (place + 1) & last)
        {
            var number = _numbers[place];
            if (number == 0)
            {
                _hashes[Candidates.Count] = hash;
                Candidates.Add(candidate);
                _numbers[place] = Candidates.Count;
                return;
            }
            if (_hashes[number - 1] != hash) continue;
            ref var kept = ref CollectionsMarshal.AsSpan(Candidates)[number - 1];
            if (keys.Of(kept, slots) != key) continue;
            var choices = worn.Changed(candidate.Choices) < worn.Changed(kept.Choices) ? candidate.Choices : kept.Choices;
            kept = new(choices, kept.Combinations + candidate.Combinations);
            return;
        }
    }
}
