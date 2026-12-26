using System.Globalization;
using System.Text;
using FellowshipSim.Core.APL;
using FellowshipSim.Core.Customization.Aspects;
using FellowshipSim.Core.Customization.Augmentations;
using FellowshipSim.Core.Customization.Gems;
using FellowshipSim.Core.Customization.StatEnchants;
using FellowshipSim.Core.Customization.ProtectiveEnchants;
using FellowshipSim.Core.Customization.Sigils;

namespace FellowshipSim.Core.Import;

public sealed record SimcProfile(CharacterBuild Build, string ActionList)
{
    public const string NoHeroProblem = "the first line names the hero: <hero>=\"<name>\"";

    public const string PrimaryStatKey = "primary_stat", StaminaKey = "stamina", ArmorKey = "armor", CritRatingKey = "crit_rating",
        HasteRatingKey = "haste_rating", ExpertiseRatingKey = "expertise_rating", SpiritRatingKey = "spirit_rating";

    public const string SourceKey = "source", StatsFromOldProfileKey = "stats_from_old_profile", TalentsKey = "talents",
        AspectsKey = "aspects", SigilsKey = "sigils", ProtectiveEnchantKey = "protective_enchant", GlyphsKey = "glyphs", GemsKey = "gems",
        GemSocketsKey = "gem_sockets", GearGemBonusesKey = "gear_gem_bonuses", StatEnchantsKey = "stat_enchants",
        StatEnchantCountsKey = "stat_enchant_counts", LegendaryKey = "legendary", BagKey = "bag";

    public const string TrueText = "true", FalseText = "false";

    public const string CritPercentKey = "crit", HastePercentKey = "haste", ExpertisePercentKey = "expertise", SpiritPercentKey = "spirit";

    public const string IdOption = "id", TempersOption = "tempers", ItemLevelOption = "ilvl", RarityOption = "rarity";

    private static readonly IReadOnlyList<string> HeldKeys = [TempersOption, ItemLevelOption, RarityOption];

    private const string PositionalOption = "";

    private readonly record struct NamedId(string Name, int Id);

    private readonly record struct RankedName(string Name, int Rank);

    private readonly record struct NamedValue(string Name, double Value);

    private readonly record struct ItemLine(GearItem Item, BagItem Held);

    private readonly record struct GearStat(string Key, double Value, int Gear);

    private readonly record struct AugmentationEntry(BuildEntry Entry, Augmentation Augmentation);

    public static IReadOnlyList<string> StatKeys { get; } =
        [PrimaryStatKey, StaminaKey, ArmorKey, CritRatingKey, HasteRatingKey, ExpertiseRatingKey, SpiritRatingKey];

    public static IReadOnlyList<string> Keys { get; } = new[]
    {
        SourceKey, PrimaryStatKey, StaminaKey, ArmorKey, CritRatingKey, HasteRatingKey, ExpertiseRatingKey, SpiritRatingKey,
        StatsFromOldProfileKey, TalentsKey, AspectsKey, SigilsKey, ProtectiveEnchantKey, GlyphsKey, GemsKey, GemSocketsKey,
        GearGemBonusesKey, StatEnchantsKey, StatEnchantCountsKey, LegendaryKey,
    }.Concat(GearSlots.All.Select(GearSlots.Key)).Append(BagKey).ToList();

    public static IReadOnlyList<string> SingleValueKeys { get; } =
    [
        .. Keys.Except([TalentsKey, AspectsKey, SigilsKey, ProtectiveEnchantKey, GlyphsKey, GemsKey, GemSocketsKey, GearGemBonusesKey, StatEnchantsKey, StatEnchantCountsKey, LegendaryKey]),
        CritPercentKey, HastePercentKey, ExpertisePercentKey, SpiritPercentKey,
    ];

    public static SimcProfile Load(string path) => Parse(File.ReadAllText(path));

    public static bool IsActionLine(string line) => line.StartsWith(AplActionLine.ListPrefix, StringComparison.Ordinal);

    public static string? HeroOf(string key) => BuildHeroes.Names.FirstOrDefault(h => AplNames.Slug(h) == key);

    public static SimcProfile Parse(string text)
    {
        var build = new CharacterBuild();
        var actions = new StringBuilder();
        var percents = new HashSet<string>();
        var comments = new List<string>();
        var afterActions = false;
        Hero? hero = null;
        var lineNumber = 0;
        foreach (var raw in text.Split('\n'))
        {
            lineNumber++;
            var line = raw.Trim();
            if (line.Length == 0)
            {
                if (afterActions)
                {
                    foreach (var comment in comments) actions.AppendLine(comment);
                    comments.Clear();
                }
                continue;
            }
            if (line.StartsWith('#'))
            {
                comments.Add(line);
                continue;
            }
            if (IsActionLine(line))
            {
                foreach (var comment in comments) actions.AppendLine(comment);
                comments.Clear();
                actions.AppendLine(line);
                afterActions = true;
                continue;
            }
            comments.Clear();
            afterActions = false;
            var equalsIndex = line.IndexOf('=');
            if (equalsIndex <= 0) throw Error(lineNumber, line, "expected key=value");
            var key = line[..equalsIndex].Trim();
            var value = line[(equalsIndex + 1)..].Trim();
            try
            {
                if (hero == null)
                {
                    var heroName = HeroOf(key)
                                   ?? throw new FormatException(NoHeroProblem);
                    build.Hero = heroName;
                    build.Name = value.Trim('"');
                    hero = BuildHeroes.Create(heroName);
                    continue;
                }
                var worn = build.Gear.Count;
                Read(build, hero, key, value, percents);
                if (build.Gear.Count > worn)
                {
                    build.SetGearStats();
                    percents.Clear();
                }
            }
            catch (FormatException exception)
            {
                throw Error(lineNumber, line, exception.Message);
            }
        }
        if (afterActions)
        {
            foreach (var comment in comments) actions.AppendLine(comment);
        }
        if (hero == null) throw new FormatException("The profile has no hero line.");
        if (percents.Contains(CritPercentKey)) build.CritRating = Math.Max(0, build.CritRating - build.EnchantRating(StatType.CritRating));
        if (percents.Contains(HastePercentKey)) build.HasteRating = Math.Max(0, build.HasteRating - build.EnchantRating(StatType.HasteRating));
        if (percents.Contains(ExpertisePercentKey)) build.ExpertiseRating = Math.Max(0, build.ExpertiseRating - build.EnchantRating(StatType.ExpertiseRating));
        if (percents.Contains(SpiritPercentKey)) build.SpiritRating = Math.Max(0, build.SpiritRating - build.EnchantRating(StatType.SpiritRating));
        if (percents.Count > 0) build.StatsFromOldProfile = true;
        return new SimcProfile(build, actions.ToString());
    }

    private static void Read(CharacterBuild build, Hero hero, string key, string value, HashSet<string> percents)
    {
        switch (key)
        {
            case SourceKey: build.LogSource = value; break;
            case PrimaryStatKey: build.PrimaryStat = Number(value); break;
            case StaminaKey: build.Stamina = Number(value); break;
            case ArmorKey: build.Armor = Number(value); break;
            case CritRatingKey: build.CritRating = Number(value); break;
            case HasteRatingKey: build.HasteRating = Number(value); break;
            case ExpertiseRatingKey: build.ExpertiseRating = Number(value); break;
            case SpiritRatingKey: build.SpiritRating = Number(value); break;
            case StatsFromOldProfileKey: build.StatsFromOldProfile = value == TrueText; break;
            case CritPercentKey:
                percents.Add(CritPercentKey);
                build.CritRating = StatDiminishingReturns.ToRating(Percent(value) - StatBlock.BaseCritChance);
                break;
            case HastePercentKey:
                percents.Add(HastePercentKey);
                build.HasteRating = StatDiminishingReturns.ToRating(Percent(value));
                break;
            case ExpertisePercentKey:
                percents.Add(ExpertisePercentKey);
                build.ExpertiseRating = StatDiminishingReturns.ToRating(Percent(value));
                break;
            case SpiritPercentKey:
                percents.Add(SpiritPercentKey);
                build.SpiritRating = StatDiminishingReturns.ToRating(Percent(value) - StatBlock.BaseSpirit);
                break;
            case TalentsKey:
                var tree = hero.TalentTreeSlots.Where(s => BuildHeroes.TalentName(build.Hero, s.TalentId) != null).Select(s => new NamedId(BuildHeroes.TalentName(build.Hero, s.TalentId)!, s.TalentId));
                foreach (var name in List(value)) build.Talents.Add(IdOf(name, tree, "talent"));
                break;
            case AspectsKey: AddAugmentations<Aspect>(build, value, "aspect"); break;
            case SigilsKey: AddAugmentations<Sigil>(build, value, "sigil"); break;
            case ProtectiveEnchantKey: AddAugmentations<ProtectiveEnchant>(build, value, "protective enchant"); break;
            case GlyphsKey:
                foreach (var (name, rank) in Ranked(value))
                {
                    build.Glyphs.Add(new BuildEntry(IdOf(name, Catalog.AllGlyphs.Select(g => new NamedId(g.Name, g.Id)), "glyph"), rank));
                }
                break;
            case GemsKey:
                foreach (var entry in List(value))
                {
                    var (name, power) = Pair(entry);
                    var colors = Enum.GetValues<GemColor>().Where(c => AplNames.Slug(c.ToString()) == name).ToList();
                    if (colors.Count == 0) throw new FormatException($"no gem '{name}'");
                    build.GemPower[colors[0]] = power;
                }
                break;
            case GemSocketsKey:
                foreach (var name in List(value))
                {
                    build.SocketedGemIds.Add((GemItem.All.FirstOrDefault(g => AplNames.Slug(g.Name) == name) ?? throw new FormatException($"no gem '{name}'")).Id);
                }
                break;
            case GearGemBonusesKey:
                foreach (var (name, count) in Ranked(value))
                {
                    var colors = Enum.GetValues<GemColor>().Where(c => AplNames.Slug(c.ToString()) == name).ToList();
                    if (colors.Count == 0) throw new FormatException($"no gem colour '{name}'");
                    build.GearGemBonuses[colors[0]] = count;
                }
                break;
            case StatEnchantsKey:
                foreach (var (name, rating) in Ranked(value))
                {
                    var enchant = StatEnchant.All.FirstOrDefault(e => e.Key == name) ?? throw new FormatException($"no stat enchant '{name}'");
                    build.StatEnchants.Add(new BuildEntry(enchant.Id, rating));
                }
                break;
            case StatEnchantCountsKey:
                foreach (var (name, count) in Ranked(value))
                {
                    var enchant = StatEnchant.All.FirstOrDefault(e => e.Key == name) ?? throw new FormatException($"no stat enchant '{name}'");
                    build.StatEnchantCounts[enchant.Id] = count;
                }
                break;
            case LegendaryKey:
            {
                var options = Options(value);
                var itemId = (int)Number(options.GetValueOrDefault(IdOption) ?? throw new FormatException("a legendary is <power>,id=<item id>"));
                var legendary = BuildHeroes.LegendaryName(build.Hero, itemId) ?? throw new FormatException($"no legendary item {itemId} for {build.Hero}");
                if (AplNames.Slug(legendary) != options[PositionalOption]) throw new FormatException($"item {itemId} grants {AplNames.Slug(legendary)}");
                build.LegendaryItemIds.Add(itemId);
                break;
            }
            case BagKey:
            {
                build.AddToBag(ReadItem(build.Hero, key, value).Held);
                break;
            }
            default:
                ReadGear(build, key, value);
                break;
        }
    }

    private static void ReadGear(CharacterBuild build, string key, string value)
    {
        var slot = GearSlots.All.FirstOrDefault(s => GearSlots.Key(s) == key);
        if (GearSlots.Key(slot) != key) throw new FormatException($"unknown key '{key}'");
        switch (slot)
        {
            case GearSlot.Relic1:
                build.Relic1ItemId = RelicItemId(value);
                AddWornWithTempers(build, GearSlot.Relic1, value);
                break;
            case GearSlot.Relic2:
                build.Relic2ItemId = RelicItemId(value);
                AddWornWithTempers(build, GearSlot.Relic2, value);
                break;
            case GearSlot.Weapon:
            {
                var options = Options(value);
                if (options.TryGetValue(IdOption, out var id))
                {
                    var itemId = (int)Number(id);
                    var item = GearItem.Find(build.Hero, itemId) ?? throw new FormatException($"{build.Hero} has no item {itemId}");
                    if (item.Kind != GearKind.Weapon) throw new FormatException($"item {itemId} is a {item.Kind.ToString().ToLowerInvariant()}, not a weapon");
                    build.WeaponAbilityId = item.WeaponAbilityId;
                }
                else
                {
                    var weapon = options[PositionalOption];
                    build.WeaponAbilityId = Catalog.AllWeapons.FirstOrDefault(w => AplNames.Slug(w.Name) == weapon)?.WeaponAbilityId
                                            ?? GameHeroData.WeaponAbilityNames.Where(w => AplNames.Slug(w.Value) == weapon).Select(w => (int?)w.Key).FirstOrDefault()
                                            ?? throw new FormatException($"no weapon '{weapon}'");
                }
                AddWornWithTempers(build, GearSlot.Weapon, value);
                break;
            }
            default:
                build.Gear.Add(Worn(build.Hero, slot, value));
                break;
        }
    }

    public string Format()
    {
        var build = Build;
        var writer = new StringBuilder();
        writer.AppendLine($"{AplNames.Slug(build.Hero)}=\"{build.Name}\"");
        if (build.LogSource.Length > 0) writer.AppendLine($"{SourceKey}={build.LogSource}");
        var totals = build.GearTotals();
        GearStat[] gearStats =
        [
            new(PrimaryStatKey, build.PrimaryStat, totals.Primary), new(StaminaKey, build.Stamina, totals.Stamina),
            new(CritRatingKey, build.CritRating, totals.Crit), new(HasteRatingKey, build.HasteRating, totals.Haste),
            new(ExpertiseRatingKey, build.ExpertiseRating, totals.Expertise), new(SpiritRatingKey, build.SpiritRating, totals.Spirit),
        ];
        var fromGear = build.Gear.Count > 0;
        foreach (var (key, value, _) in gearStats)
        {
            if (!fromGear && (key != StaminaKey || value > 0)) writer.AppendLine($"{key}={Text(value)}");
            if (!fromGear && key == StaminaKey && build.Armor > 0) writer.AppendLine($"{ArmorKey}={Text(build.Armor)}");
        }
        if (build.StatsFromOldProfile) writer.AppendLine($"{StatsFromOldProfileKey}={TrueText}");
        if (build.Talents.Count > 0)
        {
            writer.AppendLine($"{TalentsKey}={string.Join('/', build.Talents.Select(id => AplNames.Slug(BuildHeroes.TalentName(build.Hero, id) ?? throw new InvalidOperationException($"Talent {id} is not modeled"))))}");
        }
        var augmentations = build.Augmentations
            .Select(a => new AugmentationEntry(a, Catalog.CreateAugmentation(a.Id, a.Rank) ?? throw new InvalidOperationException($"Augmentation {a.Id} is not in the catalog")))
            .ToList();
        void AppendAugmentations<T>(string key) where T : Augmentation
        {
            var ofKind = augmentations.Where(a => a.Augmentation is T).ToList();
            if (ofKind.Count > 0) writer.AppendLine($"{key}={string.Join('/', ofKind.Select(a => $"{AplNames.Slug(a.Augmentation.Name)}:{a.Entry.Rank}"))}");
        }
        AppendAugmentations<Aspect>(AspectsKey);
        AppendAugmentations<Sigil>(SigilsKey);
        AppendAugmentations<ProtectiveEnchant>(ProtectiveEnchantKey);
        if (build.Glyphs.Count > 0)
        {
            writer.AppendLine($"{GlyphsKey}={string.Join('/', build.Glyphs.Select(g => $"{AplNames.Slug(Catalog.CreateGlyph(g.Id, g.Rank)?.Name ?? throw new InvalidOperationException($"Glyph {g.Id} is not in the catalog"))}:{g.Rank}"))}");
        }
        if (build.GemPower.Count > 0)
        {
            writer.AppendLine($"{GemsKey}={string.Join('/', build.GemPower.Select(g => $"{AplNames.Slug(g.Key.ToString())}:{Text(g.Value)}"))}");
        }
        if (build.SocketedGemIds.Count > 0)
        {
            writer.AppendLine($"{GemSocketsKey}={string.Join('/', build.SocketedGemIds.Select(id => AplNames.Slug((GemItem.Find(id) ?? throw new InvalidOperationException($"Gem {id} is not known")).Name)))}");
        }
        if (build.GearGemBonuses.Count > 0)
        {
            writer.AppendLine($"{GearGemBonusesKey}={string.Join('/', build.GearGemBonuses.Select(g => $"{AplNames.Slug(g.Key.ToString())}:{g.Value}"))}");
        }
        if (build.StatEnchants.Count > 0)
        {
            writer.AppendLine($"{StatEnchantsKey}={string.Join('/', build.StatEnchants.Select(e => $"{(StatEnchant.Find(e.Id) ?? throw new InvalidOperationException($"Stat enchant {e.Id} is not known")).Key}:{Text(e.Rank)}"))}");
        }
        if (build.StatEnchantCounts.Count > 0)
        {
            writer.AppendLine($"{StatEnchantCountsKey}={string.Join('/', build.StatEnchantCounts.Select(e => $"{(StatEnchant.Find(e.Key) ?? throw new InvalidOperationException($"Stat enchant {e.Key} is not known")).Key}:{e.Value}"))}");
        }
        RelicLine(writer, build, GearSlot.Relic1, build.Relic1ItemId);
        RelicLine(writer, build, GearSlot.Relic2, build.Relic2ItemId);
        foreach (var itemId in build.LegendaryItemIds)
        {
            var legendary = BuildHeroes.LegendaryName(build.Hero, itemId) ?? throw new InvalidOperationException($"Legendary item {itemId} is not in the catalog");
            writer.AppendLine($"{LegendaryKey}={AplNames.Slug(legendary)},{IdOption}={itemId}");
        }
        if (build.WeaponAbilityId != 0)
        {
            var weapon = Catalog.CreateWeapon(build.WeaponAbilityId)?.Name ?? GameHeroData.WeaponAbilityNames.GetValueOrDefault(build.WeaponAbilityId)
                            ?? throw new InvalidOperationException($"Weapon ability {build.WeaponAbilityId} is not in the catalog");
            writer.AppendLine($"{GearSlots.Key(GearSlot.Weapon)}={AplNames.Slug(weapon)}{TempersOptions(build, GearSlot.Weapon)}");
        }
        foreach (var piece in build.Gear.Where(p => GearSlots.Kind(p.Slot) is not (GearKind.Relic or GearKind.Weapon)).OrderBy(p => p.Slot))
        {
            var item = GearItem.Find(build.Hero, piece.ItemId) ?? throw new InvalidOperationException($"{build.Hero} has no item {piece.ItemId}");
            writer.AppendLine($"{GearSlots.Key(piece.Slot)}={AplNames.Slug(item.Name)},{IdOption}={piece.ItemId}{HeldOptions(item, piece.ToBagItem())}");
        }
        var bag = build.Bag.Select(b => new ItemLine(GearItem.Find(build.Hero, b.ItemId) ?? throw new InvalidOperationException($"{build.Hero} has no item {b.ItemId}"), b));
        foreach (var (item, held) in bag.OrderBy(l => l.Item.Kind).ThenBy(l => l.Item.Name, StringComparer.Ordinal).ThenBy(l => l.Item.Id))
        {
            writer.AppendLine($"{BagKey}={AplNames.Slug(item.Name)},{IdOption}={item.Id}{HeldOptions(item, held)}");
        }
        foreach (var (key, value, _) in gearStats.Where(g => fromGear && g.Value != g.Gear)) writer.AppendLine($"{key}={Text(value)}");
        if (fromGear && build.Armor > 0 && build.Armor != build.GearSheetArmor()) writer.AppendLine($"{ArmorKey}={Text(build.Armor)}");
        if (ActionList.Length > 0)
        {
            writer.AppendLine();
            writer.Append(ActionList);
        }
        return writer.ToString();
    }

    private static SimcLineException Error(int lineNumber, string line, string problem) =>
        new("Profile", lineNumber, line, problem);

    private static void AddAugmentations<T>(CharacterBuild build, string value, string kind) where T : Augmentation
    {
        var known = Catalog.AllAugmentations.OfType<T>().Select(a => new NamedId(a.Name, a.Id)).ToList();
        foreach (var (name, rank) in Ranked(value)) build.Augmentations.Add(new BuildEntry(IdOf(name, known, kind), rank));
    }

    private static IEnumerable<string> List(string value) => value.Split('/', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    private static IEnumerable<RankedName> Ranked(string value) =>
        List(value).Select(Pair).Select(p => new RankedName(p.Name, (int)p.Value));

    private static NamedValue Pair(string entry)
    {
        var at = entry.IndexOfAny([':', '=']);
        if (at <= 0) throw new FormatException($"expected name:value in '{entry}'");
        return new(entry[..at].Trim(), Number(entry[(at + 1)..]));
    }

    private static int RelicItemId(string value)
    {
        var options = Options(value);
        var itemId = (int)Number(options.GetValueOrDefault(IdOption) ?? throw new FormatException("a relic is <item>,id=<item id>"));
        var relic = Catalog.RelicItemOf(itemId) ?? throw new FormatException($"no relic item {itemId}");
        if (AplNames.Slug(relic.Name) != options[PositionalOption]) throw new FormatException($"item {itemId} is {AplNames.Slug(relic.Name)}");
        return itemId;
    }

    private static void RelicLine(StringBuilder writer, CharacterBuild build, GearSlot slot, int itemId)
    {
        if (itemId == 0) return;
        var relic = Catalog.RelicItemOf(itemId) ?? throw new InvalidOperationException($"Relic item {itemId} is not in the catalog");
        var options = build.Gear.FirstOrDefault(p => p.Slot == slot && p.ItemId == itemId) is { } piece ? HeldOptions(build.Hero, piece) : "";
        writer.AppendLine($"{GearSlots.Key(slot)}={AplNames.Slug(relic.Name)},{IdOption}={itemId}{options}");
    }

    private static string TempersOptions(CharacterBuild build, GearSlot slot) =>
        build.Gear.FirstOrDefault(p => p.Slot == slot) is { } piece ? $",{IdOption}={piece.ItemId}{HeldOptions(build.Hero, piece)}" : "";

    private static string HeldOptions(string hero, GearPiece piece) =>
        HeldOptions(GearItem.Find(hero, piece.ItemId) ?? throw new InvalidOperationException($"{hero} has no item {piece.ItemId}"), piece.ToBagItem());

    private static string HeldOptions(GearItem item, BagItem held) =>
        $",{TempersOption}={held.Tempers}" +
        (held.ItemLevel == item.ItemLevel ? "" : $",{ItemLevelOption}={held.ItemLevel}") +
        (held.Rarity == item.Rarity ? "" : $",{RarityOption}={RarityText(held.Rarity)}");

    public static string RarityText(GearRarity rarity) => rarity.ToString().ToLowerInvariant();

    private static GearPiece Worn(string hero, GearSlot slot, string value) =>
        ReadItem(hero, GearSlots.Key(slot), value, GearSlots.Kind(slot)).Held.In(slot);

    private static ItemLine ReadItem(string hero, string key, string value, GearKind? kind = null)
    {
        var options = Options(value);
        var itemId = (int)Number(options.GetValueOrDefault(IdOption) ?? throw new FormatException($"a {key} line is <item>,id=<item id>,tempers=<count>"));
        var item = GearItem.Find(hero, itemId) ?? throw new FormatException($"{hero} has no item {itemId}");
        if (kind is { } expected && item.Kind != expected) throw new FormatException($"item {itemId} is a {item.Kind.ToString().ToLowerInvariant()}, not a {expected.ToString().ToLowerInvariant()}");
        if (AplNames.Slug(item.Name) != options[PositionalOption]) throw new FormatException($"item {itemId} is {AplNames.Slug(item.Name)}");
        return new ItemLine(item, ReadHeld(item, options));
    }

    private static BagItem ReadHeld(GearItem item, IReadOnlyDictionary<string, string> options)
    {
        var name = AplNames.Slug(item.Name);
        var rarity = item.Rarity;
        if (options.TryGetValue(RarityOption, out var rarityText))
        {
            rarity = item.Rarities.FirstOrDefault(r => RarityText(r) == rarityText);
            if (rarity == default) throw new FormatException($"{name} has the rarities {string.Join(", ", item.Rarities.Select(RarityText))}, not '{rarityText}'");
        }
        var itemLevel = options.TryGetValue(ItemLevelOption, out var levelText) ? (int)Number(levelText) : item.ItemLevel;
        if (!item.ItemLevels.Contains(itemLevel))
        {
            throw new FormatException($"{name} has the item levels {item.ItemLevels[0]} to {item.ItemLevels[^1]} in steps of {GameGearData.ItemLevelStep}, not {itemLevel}");
        }
        var tempers = (int)Number(options.GetValueOrDefault(TempersOption) ?? "0");
        var most = GearLevels.HighestMaxTempers(rarity);
        if (tempers < 0 || tempers > most) throw new FormatException($"{name} takes 0 to {most} tempers");
        return new BagItem(item.Id, tempers, itemLevel, rarity);
    }

    private static void AddWornWithTempers(CharacterBuild build, GearSlot slot, string value)
    {
        var options = Options(value);
        if (!HeldKeys.Any(options.ContainsKey) || !options.TryGetValue(IdOption, out var id)) return;
        var item = GearItem.Find(build.Hero, (int)Number(id));
        if (item == null || item.Kind != GearSlots.Kind(slot)) return;
        build.Gear.Add(ReadHeld(item, options).In(slot));
    }

    private static Dictionary<string, string> Options(string value)
    {
        var parts = value.Split(',', StringSplitOptions.TrimEntries);
        var options = new Dictionary<string, string> { [PositionalOption] = parts[0] };
        foreach (var part in parts.Skip(1))
        {
            var equalsIndex = part.IndexOf('=');
            if (equalsIndex <= 0) throw new FormatException($"expected key=value in '{part}'");
            options[part[..equalsIndex]] = part[(equalsIndex + 1)..];
        }
        return options;
    }

    private static int IdOf(string name, IEnumerable<NamedId> known, string kind) =>
        known.FirstOrDefault(k => AplNames.Slug(k.Name) == name) is { Id: > 0 } found
            ? found.Id
            : throw new FormatException($"no {kind} '{name}'");

    private static double Number(string text) =>
        double.TryParse(text.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var value)
            ? value
            : throw new FormatException($"'{text}' is not a number");

    private static double Percent(string text)
    {
        var trimmed = text.Trim();
        if (!trimmed.EndsWith('%')) throw new FormatException($"'{text}' is not a percentage such as 24%");
        return Number(trimmed[..^1]) / Percentage.PerFraction;
    }

    private static string Text(double value) => value.ToString("0.##", CultureInfo.InvariantCulture);
}
