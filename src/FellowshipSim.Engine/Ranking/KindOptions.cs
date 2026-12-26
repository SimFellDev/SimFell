using FellowshipSim.Core.Import;

namespace FellowshipSim.Engine.Ranking;

internal sealed record KindOptions(IReadOnlyList<GearSlot> Slots, IReadOnlyList<KindOptions.Pick> Picks)
{
    internal readonly record struct Pick(ulong Choices, CombinationKey Key);

    private readonly record struct ItemPair(BagItem Lower, BagItem Higher);

    private readonly record struct RankedPick(Pick Pick, int Changed);

    private readonly record struct Identity(int WeaponAbilityId, RelicIds Relics);

    public bool EachPickHasItsOwnIdentity => Picks.Select(p => new Identity(p.Key.WeaponAbilityId, p.Key.Relics)).Distinct().Count() == Picks.Count;

    public static IReadOnlyList<KindOptions> Of(BagSelection selection, CombinationKeys keys) =>
    [
        .. selection.Options.Where(o => o.Value.Count > 0).Select(o => o.Key).Order().GroupBy(GearSlots.Kind)
            .Select(k => k.ToList())
            .Select(s => new KindOptions(s, s is [var first, var second] ? Pairs(selection, keys, first, second) : Singles(selection, keys, s.Single()))),
    ];

    private static IReadOnlyList<Pick> Singles(BagSelection selection, CombinationKeys keys, GearSlot slot) =>
        [.. selection.Options[slot].Select((_, i) => PickOf(keys, slot, i))];

    private static Pick PickOf(CombinationKeys keys, GearSlot slot, int option) => new(BagCandidate.Choice(slot, option), keys.Of(slot, option));

    private static IReadOnlyList<Pick> Pairs(BagSelection selection, CombinationKeys keys, GearSlot firstSlot, GearSlot secondSlot)
    {
        var pairs = new Dictionary<ItemPair, RankedPick>();
        foreach (var (firstIndex, first) in selection.Options[firstSlot].Index())
        {
            foreach (var (secondIndex, second) in selection.Options[secondSlot].Index())
            {
                if (first.ItemId == second.ItemId) continue;
                var pair = first.ItemId < second.ItemId ? new ItemPair(first.ToBagItem(), second.ToBagItem()) : new ItemPair(second.ToBagItem(), first.ToBagItem());
                var changed = Changed(selection, first) + Changed(selection, second);
                if (pairs.TryGetValue(pair, out var kept) && kept.Changed <= changed) continue;
                var one = PickOf(keys, firstSlot, firstIndex);
                var other = PickOf(keys, secondSlot, secondIndex);
                pairs[pair] = new(new(one.Choices | other.Choices, one.Key + other.Key), changed);
            }
        }
        return [.. pairs.Values.Select(p => p.Pick)];
    }

    private static int Changed(BagSelection selection, GearPiece piece) =>
        selection.Worn.Any(w => w.Slot == piece.Slot && WornChoices.IsSameCopy(w, piece)) ? 0 : 1;
}
