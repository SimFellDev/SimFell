using FellowshipSim.Core.Customization.Gems;
using FellowshipSim.Core.Customization.ProtectiveEnchants;
using FellowshipSim.Core.Customization.RelicPassives;

namespace FellowshipSim.Core.Import;

public sealed record BuildEntry(int Id, int Rank = 1, string? Name = null);

public class CharacterBuild
{
    public string Name { get; set; } = "";

    public string LogSource { get; set; } = "";

    public string Hero { get; set; } = "";

    public double PrimaryStat { get; set; }
    public double Stamina { get; set; }
    public double MaxHealth { get; set; }
    public double Armor { get; set; }
    public double CritRating { get; set; }
    public double HasteRating { get; set; }
    public double ExpertiseRating { get; set; }
    public double SpiritRating { get; set; }

    public bool StatsFromOldProfile { get; set; }

    public List<int> Talents { get; set; } = new();
    public List<BuildEntry> Augmentations { get; set; } = new();
    public List<BuildEntry> Glyphs { get; set; } = new();
    public Dictionary<GemColor, double> GemPower { get; set; } = new();
    public List<int> SocketedGemIds { get; set; } = new();
    public Dictionary<GemColor, int> GearGemBonuses { get; set; } = new();
    public List<BuildEntry> StatEnchants { get; set; } = new();
    public Dictionary<int, int> StatEnchantCounts { get; set; } = new();
    public int Relic1ItemId { get; set; }
    public int Relic2ItemId { get; set; }
    public List<int> LegendaryItemIds { get; set; } = new();
    public int WeaponAbilityId { get; set; }

    public List<GearPiece> Gear { get; set; } = new();

    public List<BagItem> Bag { get; set; } = new();

    public List<UnreadItem> UnreadItems { get; set; } = new();

    public void AddToBag(BagItem item)
    {
        var at = Bag.FindIndex(b => b.ItemId == item.ItemId);
        if (at >= 0) Bag[at] = item;
        else Bag.Add(item);
    }

    public GearStats GearTotals() =>
        Gear.Select(p => GearItem.Find(Hero, p.ItemId)?.StatsAt(p) ?? new GearStats())
            .Aggregate(new GearStats(), (sum, stats) => sum + stats);

    public double SheetArmor() => Armor > 0 ? Armor : GearSheetArmor();

    public double GearSheetArmor()
    {
        var armor = Gear.Sum(p => GearItem.Find(Hero, p.ItemId)?.ArmorAt(p.ItemLevel) ?? 0);
        return armor == 0 ? 0 : TheOak.SheetArmor(this, armor + StoicsTeachingsArmor());
    }

    private double StoicsTeachingsArmor()
    {
        var multiplier = new[] { Relic1ItemId, Relic2ItemId }.Select(Catalog.RelicPassiveOfItem).OfType<RelicPassive>()
            .Aggregate(1.0, (product, relic) => product * relic.GemPowerMultiplier);
        return Diamond.StoicsTeachingsArmorAt(Math.Floor(GemPower.GetValueOrDefault(GemColor.Diamond) * multiplier));
    }

    public IEnumerable<GearPiece> ImpliedGear()
    {
        var items = GearItem.Of(Hero);
        if (items.FirstOrDefault(i => i.Id == Relic1ItemId && i.Kind == GearKind.Relic) is { } firstRelic) yield return new GearPiece(GearSlot.Relic1, firstRelic.Id, firstRelic.MaxTempers);
        if (items.FirstOrDefault(i => i.Id == Relic2ItemId && i.Kind == GearKind.Relic) is { } secondRelic) yield return new GearPiece(GearSlot.Relic2, secondRelic.Id, secondRelic.MaxTempers);
        if (WeaponAbilityId != 0 && items.FirstOrDefault(i => i.Kind == GearKind.Weapon && i.WeaponAbilityId == WeaponAbilityId) is { } weapon)
        {
            yield return new GearPiece(GearSlot.Weapon, weapon.Id, weapon.MaxTempers);
        }
        foreach (var legendary in items.Where(i => i.Legendary && LegendaryItemIds.Contains(i.Id)))
        {
            yield return new GearPiece(GearSlots.Of(legendary.Kind).First(), legendary.Id, legendary.MaxTempers);
        }
    }

    public CharacterBuild WearingWholeGear()
    {
        var whole = Copy();
        whole.WearGear([.. Gear, .. ImpliedGear().Where(implied => Gear.All(p => p.Slot != implied.Slot))]);
        return whole;
    }

    public void SetGearStats()
    {
        var stats = GearTotals();
        Armor = 0;
        Stamina = stats.Stamina;
        PrimaryStat = stats.Primary;
        CritRating = stats.Crit;
        ExpertiseRating = stats.Expertise;
        HasteRating = stats.Haste;
        SpiritRating = stats.Spirit;
    }

    private readonly record struct WornItem(GearSlot Slot, GearItem Item);

    public void WearGear(IEnumerable<GearPiece> gear)
    {
        Gear = gear.OrderBy(p => p.Slot).ToList();
        SetGearStats();
        MaxHealth = 0;
        StatsFromOldProfile = false;
        var worn = Gear.Select(p => GearItem.Find(Hero, p.ItemId) is { } item ? new WornItem(p.Slot, item) : (WornItem?)null).OfType<WornItem>().ToList();
        GearItem? ItemOf(GearSlot slot) => worn.Where(w => w.Slot == slot).Select(w => w.Item).FirstOrDefault();
        int RelicOf(GearSlot slot) => ItemOf(slot) is { } relic && Catalog.RelicItemOf(relic.Id) != null ? relic.Id : 0;
        Relic1ItemId = RelicOf(GearSlot.Relic1);
        Relic2ItemId = RelicOf(GearSlot.Relic2);
        WeaponAbilityId = ItemOf(GearSlot.Weapon)?.WeaponAbilityId ?? 0;
        LegendaryItemIds = worn.Where(w => w.Item.Legendary && BuildHeroes.LegendaryName(Hero, w.Item.Id) != null).Select(w => w.Item.Id).ToList();
    }

    [System.Text.Json.Serialization.JsonIgnore]
    public bool HasGemSources => SocketedGemIds.Count > 0 || GearGemBonuses.Count > 0;

    public int LegendariesWorn() =>
        Gear.Select(p => p.ItemId).Where(id => GearItem.Find(Hero, id)?.Legendary == true).Union(LegendaryItemIds).Count();

    public void RecountGemPower() => GemPower = GemItem.PowerByColor(SocketedGemIds, GearGemBonuses, 1.0);

    public CharacterBuild Copy()
    {
        var copy = (CharacterBuild)MemberwiseClone();
        copy.Talents = [.. Talents];
        copy.Augmentations = [.. Augmentations];
        copy.Glyphs = [.. Glyphs];
        copy.GemPower = new(GemPower);
        copy.SocketedGemIds = [.. SocketedGemIds];
        copy.GearGemBonuses = new(GearGemBonuses);
        copy.StatEnchants = [.. StatEnchants];
        copy.StatEnchantCounts = new(StatEnchantCounts);
        copy.LegendaryItemIds = [.. LegendaryItemIds];
        copy.Gear = [.. Gear];
        copy.Bag = [.. Bag];
        copy.UnreadItems = [.. UnreadItems];
        return copy;
    }

    public double EnchantRating(StatType rating) =>
        StatEnchants.Sum(e => Customization.StatEnchants.StatEnchant.Find(e.Id) is { } enchant
                              && (enchant.FirstRating == rating || enchant.SecondRating == rating) ? e.Rank : 0);
}
