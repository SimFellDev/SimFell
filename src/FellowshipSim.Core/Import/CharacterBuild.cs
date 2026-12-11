using FellowshipSim.Core.Customization.Gems;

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

    public GearStats GearTotals() =>
        Gear.Select(p => GearItem.Find(Hero, p.ItemId) is { } item ? item.StatsAt(p.Tempers) : new GearStats())
            .Aggregate(new GearStats(), (sum, stats) => sum + stats);

    public void SetGearStats()
    {
        var stats = GearTotals();
        Stamina = stats.Stamina;
        PrimaryStat = stats.Primary;
        CritRating = stats.Crit;
        ExpertiseRating = stats.Expertise;
        HasteRating = stats.Haste;
        SpiritRating = stats.Spirit;
    }

    public double EnchantRating(StatType rating) =>
        StatEnchants.Sum(e => Customization.StatEnchants.StatEnchant.Find(e.Id) is { } enchant
                              && (enchant.FirstRating == rating || enchant.SecondRating == rating) ? e.Rank : 0);
}
