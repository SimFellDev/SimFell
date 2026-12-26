using System.Numerics;
using FellowshipSim.Core.Customization;
using FellowshipSim.Core.Import;

namespace FellowshipSim.Engine.Ranking;

internal sealed class CapacityCodes
{
    private const int CodeBits = 64;

    private readonly Dictionary<GearCapacity, ulong> _codes = [];

    public CapacityCodes(BagSelection selection)
    {
        var shift = 0;
        var varying = selection.Options.Select(o => o.Value.Concat(selection.Worn.Where(w => w.Slot == o.Key)).Select(Of).Distinct().ToList()).Where(c => c.Count > 1).SelectMany(c => c).Where(c => c != default);
        foreach (var capacity in varying.GroupBy(c => c))
        {
            var bits = BitOperations.Log2((uint)capacity.Count()) + 1;
            if (shift + bits > CodeBits) throw new SimEngineException("The bag has too many different item levels and rarities to combine");
            _codes[capacity.Key] = 1UL << shift;
            shift += bits;
        }
    }

    public ulong CodeOf(GearPiece piece) => _codes.GetValueOrDefault(Of(piece));

    private static GearCapacity Of(GearPiece piece) => GearCapacity.OfPiece(piece.Slot, piece.ItemLevel, piece.Rarity);
}
