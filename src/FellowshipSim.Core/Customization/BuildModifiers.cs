using FellowshipSim.Core.Customization.Aspects;
using FellowshipSim.Core.Customization.Gems;
using FellowshipSim.Core.Customization.ProtectiveEnchants;
using FellowshipSim.Core.Customization.Sigils;
using FellowshipSim.Core.Customization.StatEnchants;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Import;

namespace FellowshipSim.Core.Customization;

public sealed class BuildModifiers(CharacterBuild build)
{
    public int Used(EnchantSlot slot) => slot == EnchantSlot.Protective ? ProtectiveEnchants : Used(All(), slot);

    public int Distinct(EnchantSlot slot) => slot == EnchantSlot.Protective ? ProtectiveEnchants : Distinct(All(), slot);

    public bool Fits(GearCapacity capacity) => Overflow(All(), capacity) == 0;

    public IReadOnlyDictionary<Modifier, int> All()
    {
        var counts = new Dictionary<Modifier, int>();
        void Add(ModifierKind kind, int id, int count)
        {
            if (count > 0) counts.TryAdd(new Modifier(kind, id), count);
        }
        foreach (var enchant in build.StatEnchants) Add(ModifierKind.StatEnchant, enchant.Id, StatEnchantCount(build, enchant.Id));
        foreach (var (color, count) in build.GearGemBonuses) Add(ModifierKind.GemPower, (int)color, count);
        foreach (var glyph in build.Glyphs)
        {
            if (Catalog.CreateGlyph(glyph.Id, 1) != null) Add(ModifierKind.Glyph, glyph.Id, glyph.Rank);
        }
        foreach (var augmentation in build.Augmentations)
        {
            switch (Catalog.CreateAugmentation(augmentation.Id, 1))
            {
                case Sigil: Add(ModifierKind.Sigil, augmentation.Id, augmentation.Rank); break;
                case Aspect: Add(ModifierKind.Aspect, augmentation.Id, augmentation.Rank); break;
            }
        }
        return counts;
    }

    public static IReadOnlyDictionary<Modifier, int> Options(string hero)
    {
        if (BuildHeroes.Find(hero) == null) throw new ArgumentException($"no hero '{hero}'", nameof(hero));
        var options = new Dictionary<Modifier, int>();
        foreach (var enchant in StatEnchant.All) options[new Modifier(ModifierKind.StatEnchant, enchant.Id)] = MostOfOne(EnchantSlot.StatEnchants);
        foreach (var color in Enum.GetValues<GemColor>()) options[new Modifier(ModifierKind.GemPower, (int)color)] = MostOfOne(EnchantSlot.Gems);
        foreach (var glyph in Catalog.AllGlyphs) options[new Modifier(ModifierKind.Glyph, glyph.Id)] = GameIcons.GlyphMaxRanks[glyph.Id];
        foreach (var sigil in Catalog.AllAugmentations.OfType<Sigil>()) options[new Modifier(ModifierKind.Sigil, sigil.Id)] = GameIcons.AugmentationMaxRanks[sigil.Id];
        foreach (var aspect in Catalog.AllAugmentations.OfType<Aspect>()) options[new Modifier(ModifierKind.Aspect, aspect.Id)] = GameIcons.AugmentationMaxRanks[aspect.Id];
        return options;
    }

    public IReadOnlyList<ModifierChange> ToFit(GearCapacity capacity, IReadOnlyDictionary<Modifier, double> values, bool fill)
    {
        var counts = new Dictionary<Modifier, int>(All());
        var changes = new List<ModifierChange>();
        var overflow = Overflow(counts, capacity);
        foreach (var modifier in counts.Keys.OrderBy(m => values.GetValueOrDefault(m)).ThenBy(m => m.Kind).ThenBy(m => m.Id).ToList())
        {
            var worn = counts[modifier];
            while (overflow > 0 && counts[modifier] > 0)
            {
                counts[modifier]--;
                var left = Overflow(counts, capacity);
                if (left >= overflow)
                {
                    counts[modifier]++;
                    break;
                }
                overflow = left;
            }
            if (counts[modifier] < worn) changes.Add(new ModifierChange(modifier, counts[modifier] - worn));
        }
        if (!fill) return changes;

        var added = Options(build.Hero).Where(o => values.GetValueOrDefault(o.Key) > 0)
            .OrderByDescending(o => values[o.Key]).ThenBy(o => o.Key.Kind).ThenBy(o => o.Key.Id);
        foreach (var (modifier, most) in added)
        {
            var worn = counts.GetValueOrDefault(modifier);
            var count = worn;
            while (count < most)
            {
                counts[modifier] = count + 1;
                if (Overflow(counts, capacity) > 0) break;
                count++;
            }
            counts[modifier] = count;
            if (count > worn) changes.Add(new ModifierChange(modifier, count - worn));
        }
        return changes;
    }

    public static int StatEnchantCount(CharacterBuild build, int id)
    {
        var rating = build.StatEnchants.FirstOrDefault(e => e.Id == id)?.Rank ?? 0;
        return rating > 0 && build.StatEnchantCounts.TryGetValue(id, out var count) ? count : StatEnchantsFor(rating);
    }

    public static int StatEnchantsFor(double rating, int ratingPerEnchant = EnchantSlots.RatingPerStatEnchant) =>
        (int)Math.Ceiling(rating / ratingPerEnchant - Tolerance.CountRounding);

    public void LowerStatEnchantRatings(int change)
    {
        if (change == 0) return;
        var counts = build.StatEnchants.Select(e => StatEnchantCount(build, e.Id)).ToList();
        var enchants = counts.Sum();
        var sum = 0;
        var applied = 0;
        for (var i = 0; i < counts.Count; i++)
        {
            sum += counts[i];
            var due = change * sum / enchants;
            var entry = build.StatEnchants[i];
            build.StatEnchantCounts[entry.Id] = counts[i];
            build.StatEnchants[i] = entry with { Rank = Math.Max(counts[i], entry.Rank - (due - applied)) };
            applied = due;
        }
    }

    public int StatEnchantShortfall()
    {
        var counts = All();
        return Used(counts, EnchantSlot.StatEnchants) * EnchantSlots.RatingPerStatEnchant
               - GearFit.StatEnchantRating(slot => Used(counts, slot), GearCapacity.Of(build), slot => Distinct(counts, slot));
    }

    private int ProtectiveEnchants =>
        build.Augmentations.Where(a => a.Rank > 0 && Catalog.CreateAugmentation(a.Id, 1) is ProtectiveEnchant).Select(a => a.Id).Distinct().Count();

    private static int MostOfOne(EnchantSlot slot) =>
        GearFit.GearLimit(slot, GearCapacity.Most) + Math.Min(1, GearFit.WeaponLimit(slot, GearCapacity.Most));

    private static int Used(IReadOnlyDictionary<Modifier, int> counts, EnchantSlot slot) =>
        counts.Where(c => EnchantSlots.Of(c.Key.Kind) == slot).Sum(c => c.Value);

    private static int Distinct(IReadOnlyDictionary<Modifier, int> counts, EnchantSlot slot) =>
        counts.Count(c => c.Value > 0 && EnchantSlots.Of(c.Key.Kind) == slot);

    private static int Overflow(IReadOnlyDictionary<Modifier, int> counts, GearCapacity capacity) =>
        GearFit.Overflow(slot => Used(counts, slot), capacity, slot => Distinct(counts, slot));
}
