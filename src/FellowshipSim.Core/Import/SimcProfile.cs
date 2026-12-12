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
        StatEnchantCountsKey = "stat_enchant_counts", LegendaryKey = "legendary";

    public const string TrueText = "true", FalseText = "false";

    public static IReadOnlyList<string> StatKeys { get; } =
        [PrimaryStatKey, StaminaKey, ArmorKey, CritRatingKey, HasteRatingKey, ExpertiseRatingKey, SpiritRatingKey];

    public static IReadOnlyList<string> Keys { get; } = new[]
    {
        SourceKey, PrimaryStatKey, StaminaKey, ArmorKey, CritRatingKey, HasteRatingKey, ExpertiseRatingKey, SpiritRatingKey,
        StatsFromOldProfileKey, TalentsKey, AspectsKey, SigilsKey, ProtectiveEnchantKey, GlyphsKey, GemsKey, GemSocketsKey,
        GearGemBonusesKey, StatEnchantsKey, StatEnchantCountsKey, LegendaryKey,
    }.Concat(GearSlots.All.Select(GearSlots.Key)).ToList();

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
            var eq = line.IndexOf('=');
            if (eq <= 0) throw Error(lineNumber, line, "expected key=value");
            var key = line[..eq].Trim();
            var value = line[(eq + 1)..].Trim();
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
            catch (FormatException e)
            {
                throw Error(lineNumber, line, e.Message);
            }
        }
        if (afterActions)
        {
            foreach (var comment in comments) actions.AppendLine(comment);
        }
        if (hero == null) throw new FormatException("The profile has no hero line.");
        if (percents.Contains("crit")) build.CritRating = Math.Max(0, build.CritRating - build.EnchantRating(StatType.CritRating));
        if (percents.Contains("haste")) build.HasteRating = Math.Max(0, build.HasteRating - build.EnchantRating(StatType.HasteRating));
        if (percents.Contains("expertise")) build.ExpertiseRating = Math.Max(0, build.ExpertiseRating - build.EnchantRating(StatType.ExpertiseRating));
        if (percents.Contains("spirit")) build.SpiritRating = Math.Max(0, build.SpiritRating - build.EnchantRating(StatType.SpiritRating));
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
            case "crit":
                percents.Add("crit");
                build.CritRating = StatDiminishingReturns.ToRating(Percent(value) - StatBlock.BaseCritChance);
                break;
            case "haste":
                percents.Add("haste");
                build.HasteRating = StatDiminishingReturns.ToRating(Percent(value));
                break;
            case "expertise":
                percents.Add("expertise");
                build.ExpertiseRating = StatDiminishingReturns.ToRating(Percent(value));
                break;
            case "spirit":
                percents.Add("spirit");
                build.SpiritRating = StatDiminishingReturns.ToRating(Percent(value) - StatBlock.BaseSpirit);
                break;
            case TalentsKey:
                var tree = hero.TalentTreeSlots.Select(s => (Name: BuildHeroes.TalentName(build.Hero, s.TalentId), Id: s.TalentId))
                    .Where(t => t.Name != null).Select(t => (t.Name!, t.Id));
                foreach (var name in List(value)) build.Talents.Add(IdOf(name, tree, "talent"));
                break;
            case AspectsKey: AddAugmentations<Aspect>(build, value, "aspect"); break;
            case SigilsKey: AddAugmentations<Sigil>(build, value, "sigil"); break;
            case ProtectiveEnchantKey: AddAugmentations<ProtectiveEnchant>(build, value, "protective enchant"); break;
            case GlyphsKey:
                foreach (var (name, rank) in Ranked(value))
                {
                    build.Glyphs.Add(new BuildEntry(IdOf(name, Catalog.AllGlyphs.Select(g => (g.Name, g.Id)), "glyph"), rank));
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
            case "relic1":
                build.Relic1ItemId = RelicItemId(value);
                AddWornWithTempers(build, GearSlot.Relic1, value);
                break;
            case "relic2":
                build.Relic2ItemId = RelicItemId(value);
                AddWornWithTempers(build, GearSlot.Relic2, value);
                break;
            case LegendaryKey:
            {
                var options = Options(value);
                var itemId = (int)Number(options.GetValueOrDefault("id") ?? throw new FormatException("a legendary is <power>,id=<item id>"));
                var legendary = BuildHeroes.LegendaryName(build.Hero, itemId) ?? throw new FormatException($"no legendary item {itemId} for {build.Hero}");
                if (AplNames.Slug(legendary) != options[""]) throw new FormatException($"item {itemId} grants {AplNames.Slug(legendary)}");
                build.LegendaryItemIds.Add(itemId);
                break;
            }
            case "weapon":
            {
                var options = Options(value);
                if (options.TryGetValue("id", out var id))
                {
                    var itemId = (int)Number(id);
                    var item = GearItem.Find(build.Hero, itemId) ?? throw new FormatException($"{build.Hero} has no item {itemId}");
                    if (item.Kind != GearKind.Weapon) throw new FormatException($"item {itemId} is a {item.Kind.ToString().ToLowerInvariant()}, not a weapon");
                    build.WeaponAbilityId = item.WeaponAbilityId;
                }
                else
                {
                    var weapon = options[""];
                    build.WeaponAbilityId = Catalog.AllWeapons.FirstOrDefault(w => AplNames.Slug(w.Name) == weapon)?.WeaponAbilityId
                                            ?? GameHeroData.WeaponAbilityNames.Where(w => AplNames.Slug(w.Value) == weapon).Select(w => (int?)w.Key).FirstOrDefault()
                                            ?? throw new FormatException($"no weapon '{weapon}'");
                }
                AddWornWithTempers(build, GearSlot.Weapon, value);
                break;
            }
            default:
                if (GearSlots.All.FirstOrDefault(s => GearSlots.Key(s) == key) is var slot && GearSlots.Key(slot) == key)
                {
                    build.Gear.Add(Worn(build.Hero, slot, value));
                    break;
                }
                throw new FormatException($"unknown key '{key}'");
        }
    }

    public string Format()
    {
        var build = Build;
        var s = new StringBuilder();
        s.AppendLine($"{AplNames.Slug(build.Hero)}=\"{build.Name}\"");
        if (build.LogSource.Length > 0) s.AppendLine($"source={build.LogSource}");
        var totals = build.GearTotals();
        (string Key, double Value, int Gear)[] gearStats =
        [
            (PrimaryStatKey, build.PrimaryStat, totals.Primary), (StaminaKey, build.Stamina, totals.Stamina),
            (CritRatingKey, build.CritRating, totals.Crit), (HasteRatingKey, build.HasteRating, totals.Haste),
            (ExpertiseRatingKey, build.ExpertiseRating, totals.Expertise), (SpiritRatingKey, build.SpiritRating, totals.Spirit),
        ];
        var fromGear = build.Gear.Count > 0;
        foreach (var (key, value, _) in gearStats)
        {
            if (!fromGear && (key != StaminaKey || value > 0)) s.AppendLine($"{key}={Text(value)}");
            if (key == StaminaKey && build.Armor > 0) s.AppendLine($"{ArmorKey}={Text(build.Armor)}");
        }
        if (build.StatsFromOldProfile) s.AppendLine("stats_from_old_profile=true");
        if (build.Talents.Count > 0)
        {
            s.AppendLine($"talents={string.Join('/', build.Talents.Select(id => AplNames.Slug(BuildHeroes.TalentName(build.Hero, id) ?? throw new InvalidOperationException($"Talent {id} is not modeled"))))}");
        }
        var augmentations = build.Augmentations
            .Select(a => (Entry: a, Augmentation: Catalog.CreateAugmentation(a.Id, a.Rank) ?? throw new InvalidOperationException($"Augmentation {a.Id} is not in the catalog")))
            .ToList();
        void AppendAugmentations<T>(string key) where T : Augmentation
        {
            var ofKind = augmentations.Where(a => a.Augmentation is T).ToList();
            if (ofKind.Count > 0) s.AppendLine($"{key}={string.Join('/', ofKind.Select(a => $"{AplNames.Slug(a.Augmentation.Name)}:{a.Entry.Rank}"))}");
        }
        AppendAugmentations<Aspect>(AspectsKey);
        AppendAugmentations<Sigil>(SigilsKey);
        AppendAugmentations<ProtectiveEnchant>(ProtectiveEnchantKey);
        if (build.Glyphs.Count > 0)
        {
            s.AppendLine($"glyphs={string.Join('/', build.Glyphs.Select(g => $"{AplNames.Slug(Catalog.CreateGlyph(g.Id, g.Rank)?.Name ?? throw new InvalidOperationException($"Glyph {g.Id} is not in the catalog"))}:{g.Rank}"))}");
        }
        if (build.GemPower.Count > 0)
        {
            s.AppendLine($"gems={string.Join('/', build.GemPower.Select(g => $"{AplNames.Slug(g.Key.ToString())}:{Text(g.Value)}"))}");
        }
        if (build.SocketedGemIds.Count > 0)
        {
            s.AppendLine($"gem_sockets={string.Join('/', build.SocketedGemIds.Select(id => AplNames.Slug((GemItem.Find(id) ?? throw new InvalidOperationException($"Gem {id} is not known")).Name)))}");
        }
        if (build.GearGemBonuses.Count > 0)
        {
            s.AppendLine($"gear_gem_bonuses={string.Join('/', build.GearGemBonuses.Select(g => $"{AplNames.Slug(g.Key.ToString())}:{g.Value}"))}");
        }
        if (build.StatEnchants.Count > 0)
        {
            s.AppendLine($"stat_enchants={string.Join('/', build.StatEnchants.Select(e => $"{(StatEnchant.Find(e.Id) ?? throw new InvalidOperationException($"Stat enchant {e.Id} is not known")).Key}:{Text(e.Rank)}"))}");
        }
        if (build.StatEnchantCounts.Count > 0)
        {
            s.AppendLine($"stat_enchant_counts={string.Join('/', build.StatEnchantCounts.Select(e => $"{(StatEnchant.Find(e.Key) ?? throw new InvalidOperationException($"Stat enchant {e.Key} is not known")).Key}:{e.Value}"))}");
        }
        RelicLine(s, build, GearSlot.Relic1, build.Relic1ItemId);
        RelicLine(s, build, GearSlot.Relic2, build.Relic2ItemId);
        foreach (var itemId in build.LegendaryItemIds)
        {
            var legendary = BuildHeroes.LegendaryName(build.Hero, itemId) ?? throw new InvalidOperationException($"Legendary item {itemId} is not in the catalog");
            s.AppendLine($"legendary={AplNames.Slug(legendary)},id={itemId}");
        }
        if (build.WeaponAbilityId != 0)
        {
            var weapon = Catalog.CreateWeapon(build.WeaponAbilityId)?.Name ?? GameHeroData.WeaponAbilityNames.GetValueOrDefault(build.WeaponAbilityId)
                            ?? throw new InvalidOperationException($"Weapon ability {build.WeaponAbilityId} is not in the catalog");
            s.AppendLine($"weapon={AplNames.Slug(weapon)}{TempersOptions(build, GearSlot.Weapon)}");
        }
        foreach (var piece in build.Gear.Where(p => GearSlots.Kind(p.Slot) is not (GearKind.Relic or GearKind.Weapon)).OrderBy(p => p.Slot))
        {
            var item = GearItem.Find(build.Hero, piece.ItemId) ?? throw new InvalidOperationException($"{build.Hero} has no item {piece.ItemId}");
            s.AppendLine($"{GearSlots.Key(piece.Slot)}={AplNames.Slug(item.Name)},id={piece.ItemId},tempers={piece.Tempers}");
        }
        foreach (var (key, value, _) in gearStats.Where(g => fromGear && g.Value != g.Gear)) s.AppendLine($"{key}={Text(value)}");
        if (ActionList.Length > 0)
        {
            s.AppendLine();
            s.Append(ActionList);
        }
        return s.ToString();
    }

    private static SimcLineException Error(int lineNumber, string line, string problem) =>
        new("Profile", lineNumber, line, problem);

    private static void AddAugmentations<T>(CharacterBuild build, string value, string kind) where T : Augmentation
    {
        var known = Catalog.AllAugmentations.OfType<T>().Select(a => (a.Name, a.Id)).ToList();
        foreach (var (name, rank) in Ranked(value)) build.Augmentations.Add(new BuildEntry(IdOf(name, known, kind), rank));
    }

    private static IEnumerable<string> List(string value) => value.Split('/', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    private static IEnumerable<(string Name, int Rank)> Ranked(string value) =>
        List(value).Select(Pair).Select(p => (p.Name, (int)p.Value));

    private static (string Name, double Value) Pair(string entry)
    {
        var at = entry.IndexOfAny([':', '=']);
        if (at <= 0) throw new FormatException($"expected name:value in '{entry}'");
        return (entry[..at].Trim(), Number(entry[(at + 1)..]));
    }

    private static int RelicItemId(string value)
    {
        var options = Options(value);
        var itemId = (int)Number(options.GetValueOrDefault("id") ?? throw new FormatException("a relic is <item>,id=<item id>"));
        var relic = Catalog.RelicItemOf(itemId) ?? throw new FormatException($"no relic item {itemId}");
        if (AplNames.Slug(relic.Name) != options[""]) throw new FormatException($"item {itemId} is {AplNames.Slug(relic.Name)}");
        return itemId;
    }

    private static void RelicLine(StringBuilder s, CharacterBuild build, GearSlot slot, int itemId)
    {
        if (itemId == 0) return;
        var relic = Catalog.RelicItemOf(itemId) ?? throw new InvalidOperationException($"Relic item {itemId} is not in the catalog");
        var options = build.Gear.Any(p => p.Slot == slot && p.ItemId == itemId) ? $",tempers={build.Gear.First(p => p.Slot == slot).Tempers}" : "";
        s.AppendLine($"{GearSlots.Key(slot)}={AplNames.Slug(relic.Name)},id={itemId}{options}");
    }

    private static string TempersOptions(CharacterBuild build, GearSlot slot) =>
        build.Gear.FirstOrDefault(p => p.Slot == slot) is { } piece ? $",id={piece.ItemId},tempers={piece.Tempers}" : "";

    private static GearPiece Worn(string hero, GearSlot slot, string value)
    {
        var options = Options(value);
        var itemId = (int)Number(options.GetValueOrDefault("id") ?? throw new FormatException($"a {GearSlots.Key(slot)} line is <item>,id=<item id>,tempers=<count>"));
        var item = GearItem.Find(hero, itemId) ?? throw new FormatException($"{hero} has no item {itemId}");
        if (item.Kind != GearSlots.Kind(slot)) throw new FormatException($"item {itemId} is a {item.Kind.ToString().ToLowerInvariant()}, not a {GearSlots.Label(slot).ToLowerInvariant()}");
        if (AplNames.Slug(item.Name) != options[""]) throw new FormatException($"item {itemId} is {AplNames.Slug(item.Name)}");
        var tempers = (int)Number(options.GetValueOrDefault("tempers") ?? "0");
        if (tempers < 0 || tempers > item.MaxTempers) throw new FormatException($"{AplNames.Slug(item.Name)} takes 0 to {item.MaxTempers} tempers");
        return new GearPiece(slot, itemId, tempers);
    }

    private static void AddWornWithTempers(CharacterBuild build, GearSlot slot, string value)
    {
        var options = Options(value);
        if (!options.ContainsKey("tempers") || !options.TryGetValue("id", out var id)) return;
        var item = GearItem.Find(build.Hero, (int)Number(id));
        if (item == null || item.Kind != GearSlots.Kind(slot)) return;
        var tempers = (int)Number(options["tempers"]);
        if (tempers < 0 || tempers > item.MaxTempers) throw new FormatException($"{AplNames.Slug(item.Name)} takes 0 to {item.MaxTempers} tempers");
        build.Gear.Add(new GearPiece(slot, item.Id, tempers));
    }

    private static Dictionary<string, string> Options(string value)
    {
        var parts = value.Split(',', StringSplitOptions.TrimEntries);
        var options = new Dictionary<string, string> { [""] = parts[0] };
        foreach (var part in parts.Skip(1))
        {
            var eq = part.IndexOf('=');
            if (eq <= 0) throw new FormatException($"expected key=value in '{part}'");
            options[part[..eq]] = part[(eq + 1)..];
        }
        return options;
    }

    private static int IdOf(string name, IEnumerable<(string Name, int Id)> known, string kind) =>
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
