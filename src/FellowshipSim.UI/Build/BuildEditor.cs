using FellowshipSim.Core.Customization;
using FellowshipSim.Core.Customization.Gems;
using FellowshipSim.Core.Customization.ProtectiveEnchants;
using FellowshipSim.Core.Customization.RelicPassives;
using FellowshipSim.Core.Customization.StatEnchants;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Import;
using CoreCatalog = FellowshipSim.Core.Catalog;
using FellowshipSim.Engine;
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
        var rating = stat switch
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
            var key = System.Text.Json.JsonSerializer.Serialize(Build);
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
        var value = (int)Math.Max(0, Math.Round(rating));
        Build.StatEnchantCounts.Remove(enchant.Id);
        var at = Build.StatEnchants.FindIndex(e => e.Id == enchant.Id);
        if (value == 0)
        {
            if (at >= 0) Build.StatEnchants.RemoveAt(at);
        }
        else if (at >= 0) Build.StatEnchants[at] = Build.StatEnchants[at] with { Rank = value };
        else Build.StatEnchants.Add(new BuildEntry(enchant.Id, value));
    }

    public bool StatsFromOldProfile => Build.StatsFromOldProfile;

    public const int DefaultTempers = 8;

    private readonly Dictionary<GearSlot, GearChoice> _choices = new();

    public IEnumerable<GearItem> ItemsFor(GearKind kind) => GearItem.Of(Build.Hero).Where(i => i.Kind == kind);

    public GearPiece? Piece(GearSlot slot) => Build.Gear.Count > 0 ? Build.Gear.FirstOrDefault(p => p.Slot == slot) : Build.ImpliedGear().FirstOrDefault(p => p.Slot == slot);

    public GearItem? Item(GearSlot slot) => Piece(slot) is { } piece ? GearItem.Find(Build.Hero, piece.ItemId) : null;

    public int GearWorn => GearSlots.All.Count(s => Item(s) != null);

    public int Tempers(GearSlot slot) => Choice(slot).Tempers;

    public GearChoice Choice(GearSlot slot) =>
        _choices.TryGetValue(slot, out var choice) ? choice
        : Item(slot) is { } item && Piece(slot) is { } piece ? new GearChoice(item.MaxTempers > 0 ? piece.Tempers : DefaultTempers, piece.ItemLevel, piece.Rarity)
        : GearChoice.TopDrop;

    public int MaxLegendaries { get; set; } = SimSettings.DefaultMaxLegendaries;

    public void Wear(GearSlot slot, int? itemId)
    {
        var gear = GearSlots.All.Select(Piece).OfType<GearPiece>().Where(p => p.Slot != slot).ToList();
        if (itemId is { } id && GearItem.Find(Build.Hero, id) is { } item && item.Kind == GearSlots.Kind(slot))
        {
            if (item.Legendary) TakeOffLegendaries(gear, MaxLegendaries - 1);
            var choice = Choice(slot);
            var piece = choice.For(item).In(slot);
            gear.Add(piece);
            _choices[slot] = choice with { ItemLevel = piece.ItemLevel, Rarity = piece.Rarity };
        }
        SetGear(gear);
    }

    private void TakeOffLegendaries(List<GearPiece> gear, int most)
    {
        var legendaries = gear.Where(p => GearItem.Find(Build.Hero, p.ItemId) is { Legendary: true }).OrderBy(p => p.Slot).ToList();
        foreach (var piece in legendaries.Take(legendaries.Count - most)) gear.Remove(piece);
    }

    public void SetTempers(GearSlot slot, int tempers) => SetChoice(slot, Choice(slot).WithTempers(tempers));

    public void SetItemLevel(GearSlot slot, int itemLevel, GearRarity rarity) => SetChoice(slot, Choice(slot).At(itemLevel, rarity));

    private void SetChoice(GearSlot slot, GearChoice choice)
    {
        _choices[slot] = choice;
        if (Item(slot) is not { } item || !item.Drops(choice.ItemLevel, choice.Rarity)) return;
        var gear = GearSlots.All.Select(Piece).OfType<GearPiece>().Where(p => p.Slot != slot).ToList();
        gear.Add(choice.For(item).In(slot));
        SetGear(gear);
    }

    public IEnumerable<BagEntry> BagEntries => Build.Bag
        .Select(b => GearItem.Find(Build.Hero, b.ItemId) is { } item ? new BagEntry(item, b) : null).OfType<BagEntry>()
        .OrderBy(e => e.Item.Kind).ThenBy(e => e.Item.Name, StringComparer.CurrentCulture).ThenBy(e => e.Item.Id);

    public BagItem? InBag(int itemId) => Build.Bag.FirstOrDefault(b => b.ItemId == itemId);

    public bool IsWorn(int itemId) => GearSlots.All.Any(s => Piece(s)?.ItemId == itemId);

    public void AddToBag(int itemId, int tempers)
    {
        if (GearItem.Find(Build.Hero, itemId) is { } item) Build.AddToBag(new BagItem(itemId, Math.Clamp(tempers, 0, item.MaxTempers)));
    }

    public void AddToBag(int itemId, GearChoice choice)
    {
        if (GearItem.Find(Build.Hero, itemId) is { } item) Build.AddToBag(choice.For(item));
    }

    public void SetBagTempers(int itemId, int tempers)
    {
        if (InBag(itemId) is { } held) AddToBag(itemId, ChoiceOf(held).WithTempers(tempers));
    }

    public void SetBagItemLevel(int itemId, int itemLevel, GearRarity rarity)
    {
        if (InBag(itemId) is { } held) AddToBag(itemId, ChoiceOf(held).At(itemLevel, rarity));
    }

    private static GearChoice ChoiceOf(BagItem held) => new(held.Tempers, held.ItemLevel, held.Rarity);

    public void RemoveFromBag(int itemId) => Build.Bag.RemoveAll(b => b.ItemId == itemId);

    public void AddWornToBag()
    {
        foreach (var piece in GearSlots.All.Select(Piece).OfType<GearPiece>().Where(p => GearItem.Find(Build.Hero, p.ItemId) != null)) Build.AddToBag(piece.ToBagItem());
    }

    public void ClearBag() => Build.Bag.Clear();

    public static void FillBagFromLog(CharacterBuild logged, IEnumerable<BagItem> bag)
    {
        logged.Bag = [.. bag];
        new BuildEditor(logged).AddWornToBag();
    }

    private void SetGear(List<GearPiece> gear)
    {
        Modifiers.LowerStatEnchantRatings(-Modifiers.StatEnchantShortfall());
        Build.WearGear(gear);
        Modifiers.LowerStatEnchantRatings(Modifiers.StatEnchantShortfall());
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

    public BuildModifiers Modifiers { get; } = new(build);

    public GearCapacity Capacity => GearCapacity.Of(Build);

    public int Used(EnchantSlot slot) => Modifiers.Used(slot);

    public int Limit(EnchantSlot slot) => EnchantSlots.Limit(slot, Capacity);

    public int UsedTotal => Enum.GetValues<EnchantSlot>().Where(s => s != EnchantSlot.Protective).Sum(Used);

    public int TotalLimit => EnchantSlots.TotalLimit(Capacity);

    public int Room(EnchantSlot slot, int? optionId = null) => slot == EnchantSlot.Protective
        ? Math.Max(0, Limit(slot) - Used(slot))
        : GearFit.Room(slot, Used, Capacity, Distinct, another: optionId is not { } id || Worn(slot, id) == 0);

    public bool FitsGear => Modifiers.Fits(Capacity);

    public int WeaponUsed(EnchantSlot slot) => Math.Min(Math.Min(Used(slot), Distinct(slot)), GearFit.WeaponLimit(slot, Capacity));

    public int Distinct(EnchantSlot slot) => Modifiers.Distinct(slot);

    private int Worn(EnchantSlot slot, int id) => slot switch
    {
        EnchantSlot.StatEnchants => StatEnchantCount(id),
        EnchantSlot.Glyphs => GlyphRank(id),
        _ => AugmentationRank(id),
    };

    public int GearUsed(EnchantSlot slot) => Used(slot) - WeaponUsed(slot);

    public int StatEnchantCount(int id) => BuildModifiers.StatEnchantCount(Build, id);

    public void SetStatEnchantCount(StatEnchant enchant, int count)
    {
        var now = StatEnchantCount(enchant.Id);
        count = Math.Clamp(count, 0, now + Room(EnchantSlot.StatEnchants, enchant.Id));
        if (count == now) return;
        Modifiers.LowerStatEnchantRatings(-Modifiers.StatEnchantShortfall());
        SetStatEnchantRating(enchant, count * EnchantSlots.RatingPerStatEnchant);
        if (count > 0) Build.StatEnchantCounts[enchant.Id] = count;
        Modifiers.LowerStatEnchantRatings(Modifiers.StatEnchantShortfall());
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
        var multiplier = new[] { Build.Relic1ItemId, Build.Relic2ItemId }
            .Select(CoreCatalog.RelicPassiveOfItem).OfType<RelicPassive>().Aggregate(1.0, (m, r) => m * r.GemPowerMultiplier);
        return Math.Floor(Gem(color) * multiplier);
    }

    public int GemLevel(GemColor color) => Core.Customization.Gems.Gem.Create(color).LevelAt(SheetGem(color));

    public string GemLevelText(GemColor color)
    {
        var tree = Core.Customization.Gems.Gem.Create(color).Tree;
        var level = GemLevel(color);
        var next = level < tree.Count ? $"Level {level + 1} at {tree[level].RequiredPower:N0} gem power: {tree[level].Name}" : "Every level reached";
        return level > 0 ? $"Level {level} of {tree.Count}: {tree[level - 1].Name}. {next}" : next;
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
        var current = GearBonuses(color);
        if (count > current) count = Math.Min(count, current + Room(EnchantSlot.Gems));
        if (count > 0) Build.GearGemBonuses[color] = count;
        else Build.GearGemBonuses.Remove(color);
        RecountGemPower();
    }

    public bool HasGemSources => Build.HasGemSources;

    private void RecountGemPower() => Build.RecountGemPower();

    public int AugmentationRank(int id) => Build.Augmentations.FirstOrDefault(a => a.Id == id)?.Rank ?? 0;

    public void SetAugmentationRank(BuildOption augmentation, int rank) =>
        SetRank(Build.Augmentations, augmentation, Allowed(augmentation, AugmentationRank(augmentation.Id), rank));

    public int ProtectiveEnchantCount => Used(EnchantSlot.Protective);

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
        var at = entries.FindIndex(e => e.Id == option.Id);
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
        foreach (var id in build.Talents.Where(id => !tree.Contains(id) || BuildHeroes.TalentName(build.Hero, id) == null).ToList())
        {
            build.Talents.Remove(id);
            removed.Add($"talent {id}");
        }
        foreach (var augmentation in build.Augmentations.Where(a => CoreCatalog.CreateAugmentation(a.Id, a.Rank) == null).ToList())
        {
            build.Augmentations.Remove(augmentation);
            removed.Add($"augmentation {augmentation.Name ?? augmentation.Id.ToString()}");
        }
        foreach (var glyph in build.Glyphs.Where(g => CoreCatalog.CreateGlyph(g.Id, g.Rank) == null).ToList())
        {
            build.Glyphs.Remove(glyph);
            removed.Add($"glyph {glyph.Name ?? glyph.Id.ToString()}");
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
        removed.AddRange(build.UnreadItems.Select(i => i.Describe()));
        build.UnreadItems.Clear();
        foreach (var piece in build.Gear.Where(p => GearItem.Find(build.Hero, p.ItemId) is { } worn && worn.Kind == GearSlots.Kind(p.Slot) && !worn.Drops(p.ItemLevel, p.Rarity)).ToList())
        {
            build.Gear.Remove(piece);
            removed.Add($"{GearSlots.Label(piece.Slot).ToLowerInvariant()} item {piece.ItemId} at item level {piece.ItemLevel}, {piece.Rarity}");
        }
        foreach (var piece in build.Gear.Where(p => GearItem.Find(build.Hero, p.ItemId)?.Kind != GearSlots.Kind(p.Slot)).ToList())
        {
            build.Gear.Remove(piece);
            removed.Add($"{GearSlots.Label(piece.Slot).ToLowerInvariant()} item {piece.ItemId}");
        }
        foreach (var item in build.Bag.Where(b => GearItem.Find(build.Hero, b.ItemId) == null).ToList())
        {
            build.Bag.Remove(item);
            removed.Add($"bag item {item.ItemId}");
        }
        foreach (var id in build.LegendaryItemIds.Where(id => BuildHeroes.LegendaryName(build.Hero, id) == null).ToList())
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
