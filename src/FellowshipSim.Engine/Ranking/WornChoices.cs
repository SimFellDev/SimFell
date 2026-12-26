using System.Numerics;
using FellowshipSim.Core.Import;

namespace FellowshipSim.Engine.Ranking;

internal readonly struct WornChoices
{
    private readonly ulong _choices;
    private readonly ulong _slots;

    public WornChoices(BagSelection selection)
    {
        foreach (var worn in selection.Worn)
        {
            if (!selection.Options.TryGetValue(worn.Slot, out var options)) continue;
            foreach (var (index, option) in options.Index())
            {
                if (!IsSameCopy(option, worn)) continue;
                _choices |= BagCandidate.Choice(worn.Slot, index);
                _slots |= BagCandidate.Choice(worn.Slot, 1);
                break;
            }
        }
    }

    public static bool IsSameCopy(GearPiece piece, GearPiece other) =>
        piece.ItemId == other.ItemId && piece.ItemLevel == other.ItemLevel && piece.Rarity == other.Rarity;

    public int Changed(ulong choices)
    {
        var differences = choices ^ _choices;
        for (var shift = 1; shift < BagCandidate.BitsPerSlot; shift += shift) differences |= differences >> shift;
        return BitOperations.PopCount(differences & _slots);
    }
}
