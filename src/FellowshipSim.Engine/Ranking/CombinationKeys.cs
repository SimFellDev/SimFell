using FellowshipSim.Core.Import;

namespace FellowshipSim.Engine.Ranking;

public sealed class CombinationKeys
{
    private readonly CombinationKey[][] _keys = [.. GearSlots.All.Select(_ => Array.Empty<CombinationKey>())];
    private readonly int[][] _legendaries = [.. GearSlots.All.Select(_ => Array.Empty<int>())];
    private readonly IReadOnlyList<GearSlot> _slots;

    public CombinationKeys(BagSelection selection, bool armorCounts, bool capacityCounts = true)
    {
        var capacities = capacityCounts ? new CapacityCodes(selection) : null;
        _slots = [.. selection.Options.Where(o => o.Value.Count > 0).Select(o => o.Key).Order()];
        CombinationKey KeyOf(GearPiece piece) =>
            GearItem.Find(selection.Hero, piece.ItemId) is { } item ? CombinationKey.Of(item, piece, armorCounts, capacities?.CodeOf(piece) ?? 0) : default;
        Worn = selection.Worn.Select(KeyOf).Aggregate(default(CombinationKey), (sum, key) => sum + key);
        foreach (var (slot, pieces) in selection.Options)
        {
            _keys[(int)slot] = [.. pieces.Select(KeyOf)];
            _legendaries[(int)slot] = [.. _keys[(int)slot].Select(k => k.Legendaries.Count)];
        }
    }

    public CombinationKey Worn { get; }

    public CombinationKey Of(GearSlot slot, int option) => _keys[(int)slot][option];

    public CombinationKey Of(BagCandidate candidate) => Of(candidate, _slots);

    internal int LegendariesOf(BagCandidate candidate, IReadOnlyList<GearSlot> slots)
    {
        var sum = 0;
        for (var i = 0; i < slots.Count; i++) sum += _legendaries[(int)slots[i]][candidate.Option(slots[i])];
        return sum;
    }

    internal CombinationKey Of(BagCandidate candidate, IReadOnlyList<GearSlot> slots)
    {
        var sum = default(CombinationKey);
        foreach (var slot in slots) sum += Of(slot, candidate.Option(slot));
        return sum;
    }
}
