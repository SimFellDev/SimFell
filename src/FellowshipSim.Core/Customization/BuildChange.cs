using FellowshipSim.Core.Customization.Gems;
using FellowshipSim.Core.Customization.ProtectiveEnchants;
using FellowshipSim.Core.Customization.StatEnchants;
using FellowshipSim.Core.Import;

namespace FellowshipSim.Core.Customization;

public sealed record BuildChange(
    IReadOnlyList<GearPiece>? Gear = null,
    IReadOnlyList<ModifierChange>? Modifiers = null,
    IReadOnlyList<int>? SocketedGemIds = null,
    IReadOnlyList<int>? ProtectiveEnchantIds = null)
{
    public CharacterBuild ApplyTo(CharacterBuild build)
    {
        var changed = build.Copy();
        var modifiers = new BuildModifiers(changed);
        modifiers.LowerStatEnchantRatings(-modifiers.StatEnchantShortfall());
        if (Gear != null) changed.WearGear(Gear);
        if (SocketedGemIds != null)
        {
            changed.SocketedGemIds = [.. SocketedGemIds];
            changed.RecountGemPower();
        }
        foreach (var (modifier, count) in Modifiers ?? []) Change(changed, modifier, count);
        if (ProtectiveEnchantIds != null)
        {
            changed.Augmentations.RemoveAll(e => Catalog.CreateAugmentation(e.Id, e.Rank) is ProtectiveEnchant);
            changed.Augmentations.AddRange(ProtectiveEnchantIds.Select(id => new BuildEntry(id, Name: AugmentationName(id))));
        }
        modifiers.LowerStatEnchantRatings(modifiers.StatEnchantShortfall());
        return changed;
    }

    public IReadOnlyList<GearPiece> ChangedPieces(CharacterBuild build) =>
        [.. (Gear ?? []).Except(build.Gear).OrderByDescending(p => GearItem.Find(build.Hero, p.ItemId)?.Legendary == true).ThenBy(p => p.Slot)];

    private static void Change(CharacterBuild build, Modifier modifier, int count)
    {
        switch (modifier.Kind)
        {
            case ModifierKind.StatEnchant: ChangeStatEnchant(build, modifier, count); break;
            case ModifierKind.GemPower: ChangeGemPower(build, modifier, count); break;
            case ModifierKind.Glyph: ChangeRank(build.Glyphs, modifier, count, Catalog.CreateGlyph(modifier.Id, 1)?.Name ?? throw Unknown(modifier)); break;
            default: ChangeRank(build.Augmentations, modifier, count, AugmentationName(modifier.Id)); break;
        }
    }

    private static void ChangeStatEnchant(CharacterBuild build, Modifier modifier, int count)
    {
        var enchant = StatEnchant.Find(modifier.Id) ?? throw Unknown(modifier);
        var rating = build.StatEnchants.FirstOrDefault(e => e.Id == enchant.Id)?.Rank ?? 0;
        var left = BuildModifiers.StatEnchantCount(build, enchant.Id) + count;
        if (left < 0) throw TooFew(modifier);
        var changed = left == 0 ? 0 : Math.Max(left, rating + count * StatEnchant.RatingPerEnchant);
        ChangeRank(build.StatEnchants, modifier, changed - rating, enchant.Key);
        if (left == 0) build.StatEnchantCounts.Remove(enchant.Id);
        else if (rating == 0 || build.StatEnchantCounts.ContainsKey(enchant.Id)) build.StatEnchantCounts[enchant.Id] = left;
    }

    private static void ChangeGemPower(CharacterBuild build, Modifier modifier, int count)
    {
        var color = (GemColor)modifier.Id;
        if (!Enum.IsDefined(color)) throw Unknown(modifier);
        if (!build.HasGemSources && build.GemPower.Count > 0)
        {
            var power = build.GemPower.GetValueOrDefault(color) + count * GemItem.GearBonusPower;
            if (power < 0) throw TooFew(modifier);
            if (power > 0) build.GemPower[color] = power;
            else build.GemPower.Remove(color);
            return;
        }
        var bonuses = build.GearGemBonuses.GetValueOrDefault(color) + count;
        if (bonuses < 0) throw TooFew(modifier);
        if (bonuses > 0) build.GearGemBonuses[color] = bonuses;
        else build.GearGemBonuses.Remove(color);
        build.RecountGemPower();
    }

    private static void ChangeRank(List<BuildEntry> entries, Modifier modifier, int change, string name)
    {
        var at = entries.FindIndex(e => e.Id == modifier.Id);
        var rank = (at < 0 ? 0 : entries[at].Rank) + change;
        if (rank < 0) throw TooFew(modifier);
        if (at < 0)
        {
            if (rank > 0) entries.Add(new BuildEntry(modifier.Id, rank, name));
        }
        else if (rank == 0) entries.RemoveAt(at);
        else entries[at] = entries[at] with { Rank = rank };
    }

    private static string AugmentationName(int id) =>
        Catalog.CreateAugmentation(id, 1)?.Name ?? throw new InvalidOperationException($"Augmentation {id} is not in the catalog");

    private static InvalidOperationException Unknown(Modifier modifier) => new($"{modifier.Kind} {modifier.Id} is not in the catalog");

    private static InvalidOperationException TooFew(Modifier modifier) => new($"The build has fewer of {modifier.Kind} {modifier.Id} than the change removes");
}
