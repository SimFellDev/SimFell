using System.Runtime.Intrinsics;
using FellowshipSim.Core.Import;

namespace FellowshipSim.Engine.Ranking;

internal sealed class CandidateReader
{
    private readonly record struct SlotAxes(GearSlot Slot, Vector256<int>[] Options);

    private readonly record struct SlotKeys(GearSlot Slot, IReadOnlyList<CombinationKey> Keys);

    private readonly CombinationKeys _keys;
    private readonly SlotAxes[] _slots;
    private readonly ulong _identityChoices;

    public CandidateReader(BagSelection selection, bool armorCounts)
    {
        _keys = new CombinationKeys(selection, armorCounts);
        Worn = _keys.Worn;
        var options = selection.Options.Where(o => o.Value.Count > 0).Select(o => new SlotKeys(o.Key, [.. o.Value.Select((_, i) => _keys.Of(o.Key, i))])).ToList();
        _slots = [.. options.Select(o => new SlotAxes(o.Slot, [.. o.Keys.Select(StatAxes.Of)]))];
        foreach (var (slot, keys) in options)
        {
            if (keys.Select(CandidateIdentity.Of).Distinct().Skip(1).Any()) _identityChoices |= BagCandidate.Choice(slot, BagCandidate.MostOptions - 1);
            CapacityVaries |= keys.Any(k => k.Capacity != keys[0].Capacity);
        }
        CapacityVaries |= options.Sum(o => (decimal)o.Keys[0].Capacity) != Worn.Capacity;
    }

    public CombinationKey Worn { get; }

    public bool CapacityVaries { get; }

    public CombinationKey KeyOf(BagCandidate candidate) => _keys.Of(candidate);

    public Vector256<int> AxesOf(BagCandidate candidate)
    {
        var sum = Vector256<int>.Zero;
        foreach (var slot in _slots) sum += slot.Options[candidate.Option(slot.Slot)];
        return sum;
    }

    public ulong IdentityChoices(BagCandidate candidate) => candidate.Choices & _identityChoices;
}
