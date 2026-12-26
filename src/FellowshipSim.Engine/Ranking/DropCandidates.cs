using FellowshipSim.Core.Customization;
using FellowshipSim.Core.Import;

namespace FellowshipSim.Engine.Ranking;

public sealed record DropCandidates(IReadOnlyList<DropCandidate> Rows, IReadOnlyList<LeftOutDrop> LeftOut, bool ChangesCapacity, IReadOnlyList<GearItem> Items)
{
    private readonly record struct DroppedItem(GearItem Item, ItemDrop Drop);

    public static DropCandidates For(CharacterBuild build, DungeonRun run, IReadOnlyList<string> dungeons, int? dropTempers, int maxLegendaries,
        IReadOnlyDictionary<Modifier, double> values) =>
        Of(build, run, [.. GearItem.Of(build.Hero).Where(i => run.DropsItsDungeonsItems ? i.Dungeons.Any(dungeons.Contains) : i.Dungeons.Length > 0)], dropTempers, maxLegendaries, values);

    public static DropCandidates Of(CharacterBuild build, DungeonRun run, IReadOnlyList<GearItem> items, int? dropTempers, int maxLegendaries,
        IReadOnlyDictionary<Modifier, double> values)
    {
        var worn = build.WearingWholeGear();
        var capacity = GearCapacity.Of(worn);
        var ratings = new RatingValues(values);
        var drops = new RunDrops(worn, run);
        var rows = new List<DropCandidate>();
        var leftOut = new List<LeftOutDrop>();
        var changesCapacity = false;

        foreach (var (item, drop) in items.SelectMany(i => drops.Of(i).Select(d => new DroppedItem(i, d))))
        {
            foreach (var slot in GearSlots.Of(item.Kind))
            {
                var replaced = worn.Gear.FirstOrDefault(p => p.Slot == slot);
                var piece = drop.In(slot, TempersOf(item, drop));
                if (worn.Gear.Any(p => p.Slot != slot && p.ItemId == item.Id)) continue;
                if (replaced?.ItemId == item.Id && replaced.ToBagItem().IsAtLeast(piece.ToBagItem())) continue;
                var gear = Wear(worn.Gear, piece);
                var legendaries = gear.Where(p => p.Slot != slot && Find(p)?.Legendary == true).ToList();
                if (!item.Legendary || legendaries.Count < maxLegendaries)
                {
                    Add(item, drop, slot, replaced, gear);
                    continue;
                }
                foreach (var legendary in legendaries)
                {
                    if (BestRegal(gear, legendary.Slot) is { } regal) Add(item, drop, slot, replaced, Wear(gear, regal));
                    else leftOut.Add(new LeftOutDrop(item, legendary.Slot));
                }
            }
        }
        return new DropCandidates(rows, [.. leftOut.Distinct()], changesCapacity, items);

        GearItem? Find(GearPiece piece) => GearItem.Find(build.Hero, piece.ItemId);

        int TempersOf(GearItem item, ItemDrop drop)
        {
            var most = item.MaxTempersAt(drop.ItemLevel, drop.Rarity);
            return Math.Min(dropTempers ?? most, most);
        }

        GearPiece? BestRegal(IReadOnlyList<GearPiece> gear, GearSlot slot) =>
            items.Where(i => !i.Legendary && i.Kind == GearSlots.Kind(slot) && gear.All(p => p.ItemId != i.Id))
                .SelectMany(i => drops.Of(i).Select(d => new DroppedItem(i, d)))
                .OrderByDescending(d => d.Drop.Rarity).ThenByDescending(d => d.Drop.ItemLevel)
                .ThenByDescending(d => ratings.Of(d.Item.StatsAt(d.Drop.ItemLevel, d.Drop.Rarity, TempersOf(d.Item, d.Drop)))).ThenBy(d => d.Item.Id)
                .Select(d => d.Drop.In(slot, TempersOf(d.Item, d.Drop))).FirstOrDefault();

        void Add(GearItem item, ItemDrop drop, GearSlot slot, GearPiece? replaced, IReadOnlyList<GearPiece> gear)
        {
            var modifiers = ModifiersFor(gear);
            rows.Add(new DropCandidate(rows.Count + 1, item, drop, slot, replaced == null ? null : Find(replaced),
                new BuildChange(Gear: gear, Modifiers: modifiers.Count > 0 ? modifiers : null,
                    ProtectiveEnchantIds: capacity.NecklaceTree && !GearCapacity.Of(new BuildChange(Gear: gear).ApplyTo(worn)).NecklaceTree ? [] : null)));
        }

        IReadOnlyList<ModifierChange> ModifiersFor(IReadOnlyList<GearPiece> gear)
        {
            var changed = new BuildChange(Gear: gear).ApplyTo(worn);
            var capacityNow = GearCapacity.Of(changed);
            if (capacityNow == capacity) return [];
            changesCapacity = true;
            return DropCandidates.ModifiersFor(changed, capacity, capacityNow, values);
        }
    }

    internal static IReadOnlyList<ModifierChange> ModifiersFor(CharacterBuild changed, GearCapacity before, GearCapacity after, IReadOnlyDictionary<Modifier, double> values)
    {
        var modifiers = new BuildModifiers(changed);
        var removed = modifiers.ToFit(after, values, fill: false);
        var room = EnchantSlots.TotalLimit(after) - EnchantSlots.TotalLimit(before) - removed.Sum(m => m.Count);
        return room > 0 ? MostAdded(modifiers.ToFit(after, values, fill: true), room) : removed;
    }

    private static IReadOnlyList<GearPiece> Wear(IReadOnlyList<GearPiece> gear, GearPiece piece) =>
        [.. gear.Where(p => p.Slot != piece.Slot).Append(piece).OrderBy(p => p.Slot)];

    private static IReadOnlyList<ModifierChange> MostAdded(IReadOnlyList<ModifierChange> changes, int most)
    {
        var kept = new List<ModifierChange>();
        foreach (var change in changes)
        {
            var count = Math.Min(change.Count, most);
            if (count == 0) continue;
            kept.Add(change with { Count = count });
            most -= Math.Max(0, count);
        }
        return kept;
    }
}
