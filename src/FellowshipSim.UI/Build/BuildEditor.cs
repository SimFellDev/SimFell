using FellowshipSim.Core.Customization.Gems;
using FellowshipSim.Core.Customization.ProtectiveEnchants;
using FellowshipSim.Core.Customization.RelicPassives;
using FellowshipSim.Core.Customization.StatEnchants;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Import;
using CoreCatalog = FellowshipSim.Core.Catalog;
using Hero = FellowshipSim.Core.Domain.Hero;

namespace FellowshipSim.UI.Build;

public sealed class BuildEditor(CharacterBuild build)
{
    public CharacterBuild Build { get; } = build;

    public BuildCatalog Catalog => BuildCatalog.For(Build.Hero);

    public static IReadOnlyList<RatedStat> InGameOrder { get; } = [RatedStat.Crit, RatedStat.Expertise, RatedStat.Haste, RatedStat.Spirit];

    public static CharacterBuild NewBuild(string hero) => new() { Hero = hero, Name = "New build" };

    public int PointsLeft => Catalog.PointsLeft(Build.Talents);

    public bool HasTalent(int id) => Build.Talents.Contains(id);

    public bool ToggleTalent(TalentOption talent)
    {
        if (Build.Talents.Remove(talent.Slot.TalentId)) return true;
        if (talent.Slot.Cost > PointsLeft) return false;
        Build.Talents.Add(talent.Slot.TalentId);
        return true;
    }

    public void ClearTalents() => Build.Talents.Clear();

    public static string Key(RatedStat stat) => stat.ToString().ToLowerInvariant();

    public static double BasePercent(RatedStat stat) => stat switch
    {
        RatedStat.Crit => StatBlock.BaseCritChance,
        RatedStat.Spirit => StatBlock.BaseSpirit,
        _ => 0.0,
    };

    public double Rating(RatedStat stat) => stat switch
    {
        RatedStat.Crit => Build.CritRating,
        RatedStat.Haste => Build.HasteRating,
        RatedStat.Expertise => Build.ExpertiseRating,
        _ => Build.SpiritRating,
    };

    public double TotalRating(RatedStat stat)
    {
        var hero = Totals;
        var type = RatingType(stat);
        double rating = stat switch
        {
            RatedStat.Crit => hero.Stats.CritRating,
            RatedStat.Haste => hero.Stats.HasteRating,
            RatedStat.Expertise => hero.Stats.ExpertiseRating,
            _ => hero.Stats.SpiritRating,
        };
        return rating + hero.Auras.Fold(type, 0.0, SimTime.Zero);
    }

    public double TotalMainStat => Totals.PrimaryAttribute(SimTime.Zero);

    public double TotalStamina => Totals.Stats.TotalStamina;

    public void SetRating(RatedStat stat, double rating)
    {
        rating = Math.Max(0, rating);
        switch (stat)
        {
            case RatedStat.Crit: Build.CritRating = rating; break;
            case RatedStat.Haste: Build.HasteRating = rating; break;
            case RatedStat.Expertise: Build.ExpertiseRating = rating; break;
            default: Build.SpiritRating = rating; break;
        }
        Build.StatsFromOldProfile = false;
    }

    public void SetPrimaryStat(double value)
    {
        Build.PrimaryStat = Math.Max(0, value);
        Build.StatsFromOldProfile = false;
    }

    public void SetStamina(double value)
    {
        Build.Stamina = Math.Max(0, value);
        Build.StatsFromOldProfile = false;
    }

    public double Percent(RatedStat stat)
    {
        var hero = Totals;
        return stat switch
        {
            RatedStat.Crit => hero.CritChance(SimTime.Zero),
            RatedStat.Haste => hero.GetHaste(SimTime.Zero),
            RatedStat.Expertise => hero.Expertise(SimTime.Zero),
            _ => hero.SpiritPercent(SimTime.Zero),
        };
    }

    private string? _totalsFor;
    private Hero? _totals;

    private Hero Totals
    {
        get
        {
            string key = System.Text.Json.JsonSerializer.Serialize(Build);
            if (key != _totalsFor || _totals == null)
            {
                _totals = HeroImporter.ImportForSheet(Build);
                _totals.ResetForIteration();
                _totalsFor = key;
            }
            return _totals;
        }
    }

    private static StatType RatingType(RatedStat stat) => stat switch
    {
        RatedStat.Crit => StatType.CritRating,
        RatedStat.Haste => StatType.HasteRating,
        RatedStat.Expertise => StatType.ExpertiseRating,
        _ => StatType.SpiritRating,
    };

    public double StatEnchantRating(int id) => Build.StatEnchants.FirstOrDefault(e => e.Id == id)?.Rank ?? 0;

    public void SetStatEnchantRating(StatEnchant enchant, double rating)
    {
        int value = (int)Math.Max(0, Math.Round(rating));
        Build.StatEnchantCounts.Remove(enchant.Id);
        int at = Build.StatEnchants.FindIndex(e => e.Id == enchant.Id);
        if (value == 0)
        {
            if (at >= 0) Build.StatEnchants.RemoveAt(at);
        }
        else if (at >= 0) Build.StatEnchants[at] = Build.StatEnchants[at] with { Rank = value };
        else Build.StatEnchants.Add(new BuildEntry(enchant.Id, value));
    }

    public bool StatsFromOldProfile => Build.StatsFromOldProfile;

    public const int DefaultTempers = 8;

    private readonly Dictionary<GearSlot, int> _slotTempers = new();

    public IEnumerable<GearItem> ItemsFor(GearSlot slot) => GearItem.Of(Build.Hero).Where(i => i.Kind == GearSlots.Kind(slot));

    public GearPiece? Piece(GearSlot slot) => Build.Gear.Count > 0 ? Build.Gear.FirstOrDefault(p => p.Slot == slot) : Implied().FirstOrDefault(p => p.Slot == slot);

    public GearItem? Item(GearSlot slot) => Piece(slot) is { } piece ? GearItem.Find(Build.Hero, piece.ItemId) : null;

    public int GearWorn => GearSlots.All.Count(s => Item(s) != null);

    public int Tempers(GearSlot slot) =>
        _slotTempers.TryGetValue(slot, out int tempers) ? tempers
        : Item(slot) is { MaxTempers: > 0 } && Piece(slot) is { } piece ? piece.Tempers
        : DefaultTempers;

    public void Wear(GearSlot slot, int? itemId)
    {
        var gear = GearSlots.All.Select(Piece).OfType<GearPiece>().Where(p => p.Slot != slot).ToList();
        if (itemId is { } id && GearItem.Find(Build.Hero, id) is { } item && item.Kind == GearSlots.Kind(slot))
        {
            gear.Add(new GearPiece(slot, id, Math.Min(Tempers(slot), item.MaxTempers)));
        }
        SetGear(gear);
    }

    public void SetTempers(GearSlot slot, int tempers)
    {
        _slotTempers[slot] = Math.Clamp(tempers, 0, DefaultTempers);
        if (Piece(slot) is { } piece && Item(slot) is { MaxTempers: > 0 } item)
        {
            var gear = GearSlots.All.Select(Piece).OfType<GearPiece>().Where(p => p.Slot != slot).ToList();
            gear.Add(piece with { Tempers = Math.Min(_slotTempers[slot], item.MaxTempers) });
            SetGear(gear);
        }
    }

    private void SetGear(List<GearPiece> gear)
    {
        Build.Gear = gear.OrderBy(p => p.Slot).ToList();
        var worn = Build.Gear.Select(p => (Piece: p, Item: GearItem.Find(Build.Hero, p.ItemId))).Where(w => w.Item != null).ToList();
        var stats = worn.Aggregate(new GearStats(), (sum, w) => sum + w.Item!.StatsAt(w.Piece.Tempers));
        Build.Stamina = stats.Stamina;
        Build.PrimaryStat = stats.Primary;
        Build.CritRating = stats.Crit;
        Build.ExpertiseRating = stats.Expertise;
        Build.HasteRating = stats.Haste;
        Build.SpiritRating = stats.Spirit;
        Build.MaxHealth = 0;
        Build.StatsFromOldProfile = false;
        int RelicOf(GearSlot slot) => worn.FirstOrDefault(w => w.Piece.Slot == slot).Piece is { } p && CoreCatalog.RelicItemOf(p.ItemId) != null ? p.ItemId : 0;
        Build.Relic1ItemId = RelicOf(GearSlot.Relic1);
        Build.Relic2ItemId = RelicOf(GearSlot.Relic2);
        Build.WeaponAbilityId = worn.FirstOrDefault(w => w.Piece.Slot == GearSlot.Weapon).Item?.WeaponAbilityId ?? 0;
        Build.LegendaryItemIds = worn.Where(w => w.Item!.Legendary && BuildHeroes.LegendaryName(Build.Hero, w.Item.Id) != null)
            .Select(w => w.Item!.Id).ToList();
    }

    private IEnumerable<GearPiece> Implied()
    {
        var items = GearItem.Of(Build.Hero);
        if (items.FirstOrDefault(i => i.Id == Build.Relic1ItemId && i.Kind == GearKind.Relic) is { } relic1) yield return new GearPiece(GearSlot.Relic1, relic1.Id, relic1.MaxTempers);
        if (items.FirstOrDefault(i => i.Id == Build.Relic2ItemId && i.Kind == GearKind.Relic) is { } relic2) yield return new GearPiece(GearSlot.Relic2, relic2.Id, relic2.MaxTempers);
        if (Build.WeaponAbilityId != 0 && items.FirstOrDefault(i => i.Kind == GearKind.Weapon && i.WeaponAbilityId == Build.WeaponAbilityId) is { } weapon)
        {
            yield return new GearPiece(GearSlot.Weapon, weapon.Id, weapon.MaxTempers);
        }
        foreach (var legendary in items.Where(i => i.Legendary && Build.LegendaryItemIds.Contains(i.Id)))
        {
            yield return new GearPiece(GearSlots.Of(legendary.Kind).First(), legendary.Id, legendary.MaxTempers);
        }
    }

    public int? Weapon
    {
        get => Build.WeaponAbilityId == 0 ? null : Build.WeaponAbilityId;
        set => Build.WeaponAbilityId = value ?? 0;
    }

    public int? Legendary
    {
        get => Build.LegendaryItemIds.Count == 0 ? null : Build.LegendaryItemIds[0];
        set
        {
            Build.LegendaryItemIds.Clear();
            if (value is { } id) Build.LegendaryItemIds.Add(id);
        }
    }

    public int? Relic1
    {
        get => Build.Relic1ItemId == 0 ? null : Build.Relic1ItemId;
        set => Build.Relic1ItemId = value ?? 0;
    }

    public int? Relic2
    {
        get => Build.Relic2ItemId == 0 ? null : Build.Relic2ItemId;
        set => Build.Relic2ItemId = value ?? 0;
    }

    public const int RelicSlots = 2;

    public int RelicCount => (Build.Relic1ItemId != 0 ? 1 : 0) + (Build.Relic2ItemId != 0 ? 1 : 0);

    public bool HasWeapon => Build.WeaponAbilityId != 0;

    public int Used(EnchantSlot slot) => slot switch
    {
        EnchantSlot.StatEnchants => Build.StatEnchants.Sum(e => StatEnchantCount(e.Id)),
        EnchantSlot.Gems => Build.GearGemBonuses.Values.Sum(),
        EnchantSlot.Aspects => Catalog.Aspects.Sum(o => AugmentationRank(o.Id)),
        EnchantSlot.Sigils => Catalog.Sigils.Sum(o => AugmentationRank(o.Id)),
        EnchantSlot.Glyphs => Catalog.Glyphs.Sum(o => GlyphRank(o.Id)),
        _ => ProtectiveEnchantCount,
    };

    public int Limit(EnchantSlot slot) => EnchantSlots.Limit(slot, HasWeapon);

    public int UsedTotal => Enum.GetValues<EnchantSlot>().Where(s => s != EnchantSlot.Protective).Sum(Used);

    public int TotalLimit => EnchantSlots.TotalLimit(HasWeapon);

    public int Room(EnchantSlot slot, int? optionId = null) => slot == EnchantSlot.Protective
        ? Math.Max(0, Limit(slot) - Used(slot))
        : GearFit.Room(slot, Used, HasWeapon, Distinct, another: optionId is not { } id || Worn(slot, id) == 0);

    public bool FitsGear => GearFit.Fits(Used, HasWeapon, Distinct);

    public int WeaponUsed(EnchantSlot slot) => Math.Min(Math.Min(Used(slot), Distinct(slot)), GearFit.WeaponLimit(slot, HasWeapon));

    public int Distinct(EnchantSlot slot) => slot switch
    {
        EnchantSlot.StatEnchants => Build.StatEnchants.Count(e => StatEnchantCount(e.Id) > 0),
        EnchantSlot.Aspects => Catalog.Aspects.Count(o => AugmentationRank(o.Id) > 0),
        EnchantSlot.Sigils => Catalog.Sigils.Count(o => AugmentationRank(o.Id) > 0),
        EnchantSlot.Glyphs => Catalog.Glyphs.Count(o => GlyphRank(o.Id) > 0),
        _ => Build.GearGemBonuses.Count(g => g.Value > 0),
    };

    private int Worn(EnchantSlot slot, int id) => slot switch
    {
        EnchantSlot.StatEnchants => StatEnchantCount(id),
        EnchantSlot.Glyphs => GlyphRank(id),
        _ => AugmentationRank(id),
    };

    public int GearUsed(EnchantSlot slot) => Used(slot) - WeaponUsed(slot);

    public static int StatEnchantsFor(double rating) => (int)Math.Ceiling(rating / EnchantSlots.RatingPerStatEnchant - 1e-9);

    public int StatEnchantCount(int id) =>
        Build.StatEnchantCounts.TryGetValue(id, out int count) && StatEnchantRating(id) > 0 ? count : StatEnchantsFor(StatEnchantRating(id));

    public void SetStatEnchantCount(StatEnchant enchant, int count)
    {
        int now = StatEnchantCount(enchant.Id);
        count = Math.Clamp(count, 0, now + Room(EnchantSlot.StatEnchants, enchant.Id));
        if (count == now) return;
        SetStatEnchantRating(enchant, count * EnchantSlots.RatingPerStatEnchant);
        if (count > 0) Build.StatEnchantCounts[enchant.Id] = count;
    }

    private EnchantSlot SlotOf(BuildOption option) =>
        Catalog.Aspects.Any(o => o.Id == option.Id) ? EnchantSlot.Aspects
        : Catalog.Sigils.Any(o => o.Id == option.Id) ? EnchantSlot.Sigils
        : Catalog.Glyphs.Any(o => o.Id == option.Id) ? EnchantSlot.Glyphs
        : EnchantSlot.Protective;

    private int Allowed(BuildOption option, int current, int rank) =>
        rank <= current ? rank : Math.Min(rank, current + Room(SlotOf(option), option.Id));

    public bool HasRelic(int itemId) => itemId != 0 && (Build.Relic1ItemId == itemId || Build.Relic2ItemId == itemId);

    public bool ToggleRelic(int itemId)
    {
        if (Build.Relic1ItemId == itemId) Relic1 = null;
        else if (Build.Relic2ItemId == itemId) Relic2 = null;
        else if (Build.Relic1ItemId == 0) Relic1 = itemId;
        else if (Build.Relic2ItemId == 0) Relic2 = itemId;
        else return false;
        return true;
    }

    public bool AddGem(int gemId)
    {
        if (Build.SocketedGemIds.Count >= GemItem.Sockets) return false;
        SetSocket(Build.SocketedGemIds.Count, gemId);
        return true;
    }

    public int SocketedCount(int gemId) => Build.SocketedGemIds.Count(id => id == gemId);

    public double Gem(GemColor color) => Build.GemPower.GetValueOrDefault(color);

    public double SheetGem(GemColor color)
    {
        double multiplier = new[] { Build.Relic1ItemId, Build.Relic2ItemId }
            .Select(CoreCatalog.RelicPassiveOfItem).OfType<RelicPassive>().Aggregate(1.0, (m, r) => m * r.GemPowerMultiplier);
        return Math.Floor(Gem(color) * multiplier);
    }

    public void SetGem(GemColor color, double power)
    {
        if (power > 0) Build.GemPower[color] = power;
        else Build.GemPower.Remove(color);
    }

    public GemItem? Socket(int socket) => socket < Build.SocketedGemIds.Count ? GemItem.Find(Build.SocketedGemIds[socket]) : null;

    public void SetSocket(int socket, int? gemId)
    {
        var sockets = Enumerable.Range(0, GemItem.Sockets).Select(i => Socket(i)?.Id).ToArray();
        sockets[socket] = gemId is { } id && GemItem.Find(id) != null ? id : null;
        Build.SocketedGemIds = sockets.OfType<int>().ToList();
        RecountGemPower();
    }

    public int GearBonuses(GemColor color) => Build.GearGemBonuses.GetValueOrDefault(color);

    public void SetGearBonuses(GemColor color, int count)
    {
        int current = GearBonuses(color);
        if (count > current) count = Math.Min(count, current + Room(EnchantSlot.Gems));
        if (count > 0) Build.GearGemBonuses[color] = count;
        else Build.GearGemBonuses.Remove(color);
        RecountGemPower();
    }

    public bool HasGemSources => Build.SocketedGemIds.Count > 0 || Build.GearGemBonuses.Count > 0;

    private void RecountGemPower()
    {
        Build.GemPower = GemItem.PowerByColor(Build.SocketedGemIds, Build.GearGemBonuses, 1.0);
    }

    public int AugmentationRank(int id) => Build.Augmentations.FirstOrDefault(a => a.Id == id)?.Rank ?? 0;

    public void SetAugmentationRank(BuildOption augmentation, int rank) =>
        SetRank(Build.Augmentations, augmentation, Allowed(augmentation, AugmentationRank(augmentation.Id), rank));

    public int ProtectiveEnchantCount => Catalog.ProtectiveEnchants.Count(p => AugmentationRank(p.Id) > 0);

    public bool ToggleProtectiveEnchant(BuildOption enchant)
    {
        if (AugmentationRank(enchant.Id) > 0)
        {
            SetAugmentationRank(enchant, 0);
            return true;
        }
        if (Room(EnchantSlot.Protective) == 0) return false;
        SetAugmentationRank(enchant, 1);
        return true;
    }

    public int GlyphRank(int id) => Build.Glyphs.FirstOrDefault(g => g.Id == id)?.Rank ?? 0;

    public void SetGlyphRank(BuildOption glyph, int rank) => SetRank(Build.Glyphs, glyph, Allowed(glyph, GlyphRank(glyph.Id), rank));

    private static void SetRank(List<BuildEntry> entries, BuildOption option, int rank)
    {
        rank = Math.Clamp(rank, 0, option.MaxRank);
        int at = entries.FindIndex(e => e.Id == option.Id);
        if (rank == 0)
        {
            if (at >= 0) entries.RemoveAt(at);
        }
        else if (at >= 0) entries[at] = entries[at] with { Rank = rank };
        else entries.Add(new BuildEntry(option.Id, rank, option.Name));
    }

    public static IReadOnlyList<string> RemoveUnknown(CharacterBuild build)
    {
        var removed = new List<string>();
        var tree = BuildHeroes.Create(build.Hero).TalentTreeSlots.Select(s => s.TalentId).ToHashSet();
        foreach (int id in build.Talents.Where(id => !tree.Contains(id) || BuildHeroes.TalentName(build.Hero, id) == null).ToList())
        {
            build.Talents.Remove(id);
            removed.Add($"talent {id}");
        }
        foreach (var a in build.Augmentations.Where(a => CoreCatalog.CreateAugmentation(a.Id, a.Rank) == null).ToList())
        {
            build.Augmentations.Remove(a);
            removed.Add($"augmentation {a.Name ?? a.Id.ToString()}");
        }
        foreach (var g in build.Glyphs.Where(g => CoreCatalog.CreateGlyph(g.Id, g.Rank) == null).ToList())
        {
            build.Glyphs.Remove(g);
            removed.Add($"glyph {g.Name ?? g.Id.ToString()}");
        }
        if (build.Relic1ItemId != 0 && CoreCatalog.RelicPassiveOfItem(build.Relic1ItemId) == null)
        {
            removed.Add($"relic item {build.Relic1ItemId}");
            build.Relic1ItemId = 0;
        }
        if (build.Relic2ItemId != 0 && CoreCatalog.RelicPassiveOfItem(build.Relic2ItemId) == null)
        {
            removed.Add($"relic item {build.Relic2ItemId}");
            build.Relic2ItemId = 0;
        }
        foreach (var piece in build.Gear.Where(p => GearItem.Find(build.Hero, p.ItemId)?.Kind != GearSlots.Kind(p.Slot)).ToList())
        {
            build.Gear.Remove(piece);
            removed.Add($"{GearSlots.Label(piece.Slot).ToLowerInvariant()} item {piece.ItemId}");
        }
        foreach (int id in build.LegendaryItemIds.Where(id => BuildHeroes.LegendaryName(build.Hero, id) == null).ToList())
        {
            build.LegendaryItemIds.Remove(id);
            removed.Add($"legendary item {id}");
        }
        if (build.WeaponAbilityId != 0 && CoreCatalog.CreateWeapon(build.WeaponAbilityId) == null
            && !(BuildHeroes.Find(build.Hero) is { } hero && BuildCatalog.For(hero).Weapons.Any(w => w.Id == build.WeaponAbilityId)))
        {
            removed.Add($"weapon with ability {build.WeaponAbilityId}");
            build.WeaponAbilityId = 0;
        }
        return removed;
    }
}
