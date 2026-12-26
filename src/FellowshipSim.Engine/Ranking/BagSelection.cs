using FellowshipSim.Core.Import;

namespace FellowshipSim.Engine.Ranking;

public sealed record BagSelection(IReadOnlyDictionary<GearSlot, IReadOnlyList<GearPiece>> Options, int MaxLegendaries)
{
    public required string Hero { get; init; }

    public IReadOnlyList<GearPiece> Worn { get; init; } = [];

    public static BagSelection For(CharacterBuild build, IReadOnlySet<int> leftOut, IReadOnlySet<GearSlot> locked, int maxLegendaries)
    {
        var options = GearSlots.All.ToDictionary(s => s, s => locked.Contains(s) ? WornAlone(build, s) : OptionsOf(build, s, leftOut));
        foreach (var pair in GearSlots.All.GroupBy(GearSlots.Kind).Select(k => k.ToList()).Where(s => s.Count > 1))
        {
            KeepDifferentItems(build, options, pair[0], pair[1]);
        }
        return new(options.Where(o => o.Value.Count > 0).ToDictionary(o => o.Key, o => o.Value), maxLegendaries) { Hero = build.Hero, Worn = [.. build.Gear] };
    }

    private static GearPiece? WornIn(CharacterBuild build, GearSlot slot) => build.Gear.FirstOrDefault(p => p.Slot == slot);

    private static IReadOnlyList<GearPiece> WornAlone(CharacterBuild build, GearSlot slot) => WornIn(build, slot) is { } worn ? [worn] : [];

    private static IReadOnlyList<GearPiece> OptionsOf(CharacterBuild build, GearSlot slot, IReadOnlySet<int> leftOut)
    {
        var inBag = build.Bag.Select(b => b.ItemId).Where(id => GearItem.Find(build.Hero, id)?.Kind == GearSlots.Kind(slot));
        List<GearPiece> options =
        [
            .. WornAlone(build, slot).Select(p => p.ItemId).Concat(inBag).Distinct().Where(id => !leftOut.Contains(id))
                .SelectMany(id => Copies(build, id)).Select(c => c.In(slot)),
        ];
        return options.Count > 0 ? options : WornAlone(build, slot);
    }

    private static IReadOnlyList<BagItem> Copies(CharacterBuild build, int itemId)
    {
        var copies = build.Gear.Where(p => p.ItemId == itemId).Select(p => p.ToBagItem()).Concat(build.Bag.Where(b => b.ItemId == itemId)).Distinct().ToList();
        return [.. copies.Where(c => !copies.Any(o => o != c && o.IsAtLeast(c)))];
    }

    private static void KeepDifferentItems(CharacterBuild build, Dictionary<GearSlot, IReadOnlyList<GearPiece>> options, GearSlot first, GearSlot second)
    {
        if (options[first].Count == 0 || options[second].Count == 0) return;
        var only = options[first][0].ItemId;
        if (options[first].Concat(options[second]).Any(p => p.ItemId != only)) return;
        if (WornIn(build, second) is { } wornSecond && wornSecond.ItemId != only) options[second] = [wornSecond];
        else if (WornIn(build, first) is { } wornFirst && wornFirst.ItemId != only) options[first] = [wornFirst];
        else options[WornIn(build, first) == null && WornIn(build, second) != null ? first : second] = [];
    }
}
