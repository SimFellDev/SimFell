using System.Collections.Immutable;
using System.Globalization;
using System.Text;
using System.Text.Json;
using Fellowship.SDK;
using Fellowship.SDK.Calculations;
using Fellowship.SDK.Documents;
using Fellowship.SDK.Models;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;
using static FellowshipSim.Codex.Generators.ExportMarkers;

namespace FellowshipSim.Codex.Generators;

[Generator(LanguageNames.CSharp)]
public sealed class ItemGenerator : IIncrementalGenerator
{
    private const string Namespace = "FellowshipSim.Core.Import";

    private const int StaminaIndex = 0;
    private const int PrimaryAttributeIndex = 1;
    private const int CritChanceIndex = 2;
    private const int ExpertiseIndex = 3;
    private const int HasteIndex = 4;
    private const int SpiritIndex = 5;
    private const int ArmorIndex = 6;
    private const int StatCount = 7;
    private const int UnheldStatIndex = -1;
    private const string StaminaStat = "Stamina";
    private const string CritChanceStat = "CritChance";
    private const string ExpertiseStat = "Expertise";
    private const string HasteStat = "Haste";
    private const string SpiritStat = "Spirit";
    private const string ArmorStat = "Armor";
    private const int ArmorTolerance = 1;

    private static readonly DiagnosticDescriptor UnheldStat = new(
        "CODEX040", "An item has a stat no build holds",
        "Item {0} ({1}) of {2} has the stat {3}, and no build holds it", "Codex", DiagnosticSeverity.Error, true);

    private static readonly DiagnosticDescriptor TemperCheck = new(
        "CODEX041", "An item at an item level, rarity and tempers has other stats than the generated tables",
        "Item {0} ({1}) of {2} at item level {3}, rarity {4} and {5} tempers has the stats {6}, and the generated tables have {7}", "Codex", DiagnosticSeverity.Error, true);

    private static readonly DiagnosticDescriptor NoGearKind = new(
        "CODEX042", "A wearable slot has no GearKind member",
        "The wearable slot {0} has no GearKind member of its name or of its singular", "Codex", DiagnosticSeverity.Error, true);

    private static readonly DiagnosticDescriptor SharedId = new(
        "CODEX043", "Two items of one hero have one ID",
        "{0} has two items with the ID {1}: {2}", "Codex", DiagnosticSeverity.Error, true);

    private static readonly DiagnosticDescriptor NoWeaponAbility = new(
        "CODEX044", "A weapon power grants no ability",
        "Item {0} ({1}) of {2} grants weapon power {3}, and the weapon power grants no ability", "Codex", DiagnosticSeverity.Error, true);

    private static readonly DiagnosticDescriptor NoSlotIcon = new(
        "CODEX045", "A wearable slot has no empty slot icon",
        "The wearable slot {0} has no icon in slotIcons", "Codex", DiagnosticSeverity.Error, true);

    private static readonly DiagnosticDescriptor ArmorCheck = new(
        "CODEX060", "An item's armor differs from the SDK's by more than the rounding",
        "Item {0} ({1}) of {2} at item level {3} has {4} armor, and the SDK has {5}", "Codex", DiagnosticSeverity.Error, true);

    private static readonly DiagnosticDescriptor RarityRules = new(
        "CODEX061", "A rarity's modifier slots differ by rule set, or an item's rarity has no rule",
        "Rarity {0} of the rule set {1} has the modifier slots {2}", "Codex", DiagnosticSeverity.Error, true);

    private const string NoArmorType = "None";

    private const string WholeType = "int";
    private const string RarityType = "GearRarity";

    private const string WeaponTreeSlot = "WeaponTraitTree";
    private const string NecklaceTreeSlot = "NecklaceTraitTree";

    private static readonly IReadOnlyList<ModifierSlotName> ModifierSlotNames =
    [
        new("StatEnchant", "StatEnchant"), new("GemPower", "GemPower"), new("Glyph", "AbilityRank"), new("Sigil", "HeroicTrait"), new("Aspect", "MajorTrait"),
    ];

    private readonly record struct ModifierSlotName(string Kind, string Slot);

    private readonly record struct StatKey(string Slot, GearStatPool Pool, int Weight);

    private readonly record struct ArmorKey(string Slot, string ArmorType);

    private sealed record Item(string Hero, int Id, string Name, string Slot, bool Legendary, int WeaponAbilityId, EquatableArray<int> Weights,
        string ArmorType, EquatableArray<string> Dungeons, string Icon);

    private sealed record Slot(string Name, string Icon);

    private sealed record Problem(string Id, EquatableArray<string> Arguments);

    private sealed record Export(EquatableArray<Item> Items, GearLevels Levels, EquatableArray<Slot> Slots, EquatableArray<Problem> Problems, string? BuildDate);

    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var export = context.AdditionalTextsProvider
            .Where(f => Path.GetFileName(f.Path) is ExportFiles.Entities or ExportFiles.Settings)
            .Collect()
            .Select((all, ct) => Read(all, ct));
        context.RegisterSourceOutput(export.Combine(GearKinds.Of(context.CompilationProvider)), (spc, pair) => Write(spc, pair.Left, pair.Right));
    }

    private static Export? Read(ImmutableArray<AdditionalText> files, CancellationToken ct)
    {
        var entities = files.FirstOrDefault(f => Path.GetFileName(f.Path) == ExportFiles.Entities)?.GetText(ct);
        var settingsText = files.FirstOrDefault(f => Path.GetFileName(f.Path) == ExportFiles.Settings)?.GetText(ct);
        if (entities == null || settingsText == null) return null;

        var settings = ExportReader.ReadSettings(settingsText.ToString());
        var buildDate = settings.BuildDate?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

        var documents = new List<ItemDocument>();
        var powers = new Dictionary<int, WeaponPowerDocument>();
        foreach (var line in entities.Lines)
        {
            ct.ThrowIfCancellationRequested();
            var text = line.ToString();
            if (!text.Contains(ItemMarker) && !text.Contains(WeaponPowerMarker)) continue;
            EntityDocument? document;
            try
            {
                document = JsonSerializer.Deserialize<EntityDocument>(text, EntityDocuments.Options);
            }
            catch (JsonException)
            {
                continue;
            }
            switch (document)
            {
                case ItemDocument item:
                    documents.Add(item);
                    break;
                case WeaponPowerDocument power:
                    powers[power.Id] = power;
                    break;
            }
        }

        var wearable = settings.Items.SlotNames.Values.Where(settings.StatCalculation.SlotWeights.ContainsKey).Distinct().ToList();
        var slots = wearable.Select(s => new Slot(s, settings.SlotIcons.TryGetValue(s, out var icon) ? Textures.Url(icon) : "")).ToList();

        var export = new FellowshipExport(settings, [.. documents]);
        var problems = new List<Problem>();
        var items = new List<Item>();
        var step = settings.Items.ItemLevelsPerUpgrade;
        var top = settings.DropItemLevels.Min(l => l.ItemLevel);
        var topLegendary = settings.DropItemLevels.Max(l => l.ItemLevel);
        int[] levels = [.. Enumerable.Range(1, topLegendary / step).Select(i => i * step)];
        int[] staminaPerTemper = [.. levels.Select(l => (int)Math.Round(Tempering.StaminaMultiplier(settings.Items, l)))];
        var statRows = new Dictionary<StatKey, int[]>();
        var armorRows = new Dictionary<ArmorKey, int[]>();
        var rarities = new SortedDictionary<int, GearRarityRow>();
        var firstLevels = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var document in documents)
        {
            ct.ThrowIfCancellationRequested();
            if (document.EnabledInGame is false || document.Hero is not { } heroOf || document.Slot is not { } slot || !wearable.Contains(slot)) continue;
            var dungeons = (document.Sources ?? []).Where(s => s.Kind == SourceKind.Dungeon).Select(s => s.Name).ToList();
            if (dungeons.Count == 0 && document.Grants is not { Type: EntityType.RelicPassive }) continue;

            var hero = heroOf.ToString();
            var name = (document.Name ?? "").Trim();
            var id = document.Id.ToString(CultureInfo.InvariantCulture);
            var stats = levels.Select(l => StatsOf(export, document, l, 0, null, hero, problems)).ToList();
            if (stats.Any(s => s == null)) continue;
            var weights = WeightsOf(export, document);
            var armorType = document.ArmorType?.ToString() ?? NoArmorType;
            for (var stat = 0; stat < ArmorIndex; stat++)
            {
                if (weights[stat] > 0) statRows.TryAdd(new StatKey(slot, PoolOf(stat), weights[stat]), [.. stats.Select(s => s![stat])]);
            }
            if (armorType != NoArmorType) armorRows.TryAdd(new ArmorKey(slot, armorType), [.. stats.Select(s => s![ArmorIndex])]);

            var guaranteed = new List<int>();
            foreach (var rarity in document.Rarities is { Count: > 0 } several ? several : [document.Rarity ?? Rarity.Common])
            {
                var tier = (int)rarity;
                if (document.RuleSet is not { } ruleSet || !settings.StatCalculation.RarityAdditions.TryGetValue(ruleSet, out var rules) || !rules.TryGetValue(tier, out var rule)
                    || settings.Rarities.FirstOrDefault(r => r.Tier == tier) is not { } entry)
                {
                    problems.Add(new Problem(RarityRules.Id, new([rarity.ToString(), document.RuleSet ?? "", ""])));
                    continue;
                }
                guaranteed.AddRange(rule.GuaranteedSlots.Select(s => settings.StatCalculation.SlotDefinitions[s].MinimumItemLevel));
                var scaling = new ItemScaling { Rarity = tier.ToString(CultureInfo.InvariantCulture) };
                if (!rarities.TryGetValue(tier, out var row))
                {
                    rarities[tier] = row = new GearRarityRow(tier, entry.DisplayName, rule.RandomRolls,
                        new([.. levels.Select(l => export.MaxUpgrades(document, scaling with { ItemLevel = l }) ?? 0)]));
                }
                else if (row.ModifierSlots != rule.RandomRolls)
                {
                    problems.Add(new Problem(RarityRules.Id, new([rarity.ToString(), ruleSet, rule.RandomRolls.ToString(CultureInfo.InvariantCulture)])));
                }
                var most = row.MaxTempers.ToList();
                foreach (var (index, level) in levels.Index())
                {
                    foreach (var tempers in new[] { 0, most[index] }.Distinct())
                    {
                        if (StatsOf(export, document, level, tempers, scaling.Rarity, hero, problems) is not { } actual) continue;
                        int[] expected =
                        [
                            .. Enumerable.Range(0, ArmorIndex).Select(s => weights[s] == 0 ? 0
                                : statRows[new StatKey(slot, PoolOf(s), weights[s])][index] + tempers * (s == StaminaIndex ? staminaPerTemper[index] : 1)),
                            armorType == NoArmorType ? 0 : armorRows[new ArmorKey(slot, armorType)][index],
                        ];
                        if (actual.SequenceEqual(expected)) continue;
                        problems.Add(new Problem(TemperCheck.Id, new([id, name, hero, level.ToString(CultureInfo.InvariantCulture), entry.DisplayName,
                            tempers.ToString(CultureInfo.InvariantCulture), $"[{string.Join(", ", actual)}]", $"[{string.Join(", ", expected)}]"])));
                    }
                }
            }
            if (document.Rarity != Rarity.Legendary)
            {
                var first = guaranteed.Count == 0 ? step : Math.Max(step, guaranteed.Min());
                firstLevels[slot] = Math.Min(first, firstLevels.GetValueOrDefault(slot, first));
            }

            var weaponAbility = 0;
            if (document.Grants is { Type: EntityType.WeaponPower } granted)
            {
                if (powers.TryGetValue(granted.Id, out var power) && power.Grants?.FirstOrDefault(g => g.Type == EntityType.Ability) is { } ability)
                {
                    weaponAbility = ability.Id;
                }
                else
                {
                    problems.Add(new Problem(NoWeaponAbility.Id, new([id, name, hero, granted.Id.ToString(CultureInfo.InvariantCulture)])));
                }
            }
            var icon = document.Icon is { Length: > 0 } texture ? Textures.Url(texture) : "";
            items.Add(new Item(hero, document.Id, name, slot, document.Rarity == Rarity.Legendary, weaponAbility,
                new([.. weights]), armorType, new([.. dungeons]), icon));
        }
        var definitions = settings.StatCalculation.SlotDefinitions;
        var gearLevels = new GearLevels(step, top, FirstLegendaryLevel(settings), topLegendary, new([.. staminaPerTemper]),
            new([.. levels.Select(l => (int)CurveReading.At(settings.Items.StatEnchantPower, l))]),
            new([.. rarities.Values]),
            new([.. firstLevels.Select(f => new NamedLevel(f.Key, f.Value))]),
            new([.. ModifierSlotNames.Select(m => new NamedLevel(m.Kind, definitions[m.Slot].MinimumItemLevel))]),
            definitions[WeaponTreeSlot].MinimumItemLevel, definitions[NecklaceTreeSlot].MinimumItemLevel,
            new([.. statRows.OrderBy(r => r.Key.Pool).ThenBy(r => r.Key.Weight).Select(r => new GearStatRow(r.Key.Slot, r.Key.Pool, r.Key.Weight, new([.. r.Value])))]),
            new([.. armorRows.OrderBy(r => r.Key.ArmorType, StringComparer.Ordinal).Select(r => new GearArmorRow(r.Key.Slot, r.Key.ArmorType, new([.. r.Value])))]));
        return new Export(new([.. items]), gearLevels, new([.. slots]), new([.. problems]), buildDate);
    }

    private static int FirstLegendaryLevel(SettingsFile settings) =>
        (int)settings.RunRewards.SelectMany(r => r.ItemLevel?.Legendary?.Points ?? []).Min(p => p.Value);

    private static GearStatPool PoolOf(int stat) => stat switch
    {
        StaminaIndex => GearStatPool.Stamina,
        PrimaryAttributeIndex => GearStatPool.Primary,
        _ => GearStatPool.Secondary,
    };

    private static int StatIndex(FellowshipExport export, string? stat) => stat switch
    {
        StaminaStat => StaminaIndex,
        CritChanceStat => CritChanceIndex,
        ExpertiseStat => ExpertiseIndex,
        HasteStat => HasteIndex,
        SpiritStat => SpiritIndex,
        ArmorStat => ArmorIndex,
        { } primary when export.PrimaryAttributes.Contains(primary) => PrimaryAttributeIndex,
        _ => UnheldStatIndex,
    };

    private static int[] WeightsOf(FellowshipExport export, ItemDocument item)
    {
        var weights = new int[ArmorIndex];
        foreach (var declared in item.Stats ?? []) weights[StatIndex(export, declared.Stat)] += declared.Weight;
        return weights;
    }

    private static int[]? StatsOf(FellowshipExport export, ItemDocument item, int level, int tempers, string? rarity, string hero, List<Problem> problems)
    {
        var stats = new int[StatCount];
        foreach (var line in export.Stats(item, new ItemScaling { ItemLevel = level, Upgrades = tempers, Rarity = rarity }))
        {
            var at = StatIndex(export, line.Stat);
            if (at == UnheldStatIndex)
            {
                problems.Add(new Problem(UnheldStat.Id, new([item.Id.ToString(CultureInfo.InvariantCulture), (item.Name ?? "").Trim(), hero, line.Stat ?? line.DisplayName])));
                return null;
            }
            stats[at] += (int)line.Value;
        }
        var sdkArmor = stats[ArmorIndex];
        stats[ArmorIndex] = ArmorOf(export.Settings.StatCalculation, item, level);
        if (Math.Abs(stats[ArmorIndex] - sdkArmor) > ArmorTolerance)
        {
            problems.Add(new Problem(ArmorCheck.Id, new([item.Id.ToString(CultureInfo.InvariantCulture), (item.Name ?? "").Trim(), hero,
                level.ToString(CultureInfo.InvariantCulture), stats[ArmorIndex].ToString(CultureInfo.InvariantCulture), sdkArmor.ToString(CultureInfo.InvariantCulture)])));
        }
        return stats;
    }

    private static int ArmorOf(StatCalculationFile calculation, ItemDocument item, int level)
    {
        if (item.Slot is not { } slot || item.ArmorType?.ToString() is not { } type) return 0;
        var slotWeight = (float)calculation.SlotWeights[slot].ArmorWeight;
        var typeWeight = calculation.ArmorWeights[type];
        var perLevel = (float)typeWeight.ArmorWeight;
        var flat = (float)typeWeight.FlatArmor;
        var pool = (float)(level * perLevel) + flat;
        return (int)MathF.Ceiling(slotWeight * pool);
    }

    private static void Write(SourceProductionContext context, Export? export, EquatableArray<string> kinds)
    {
        if (export == null || !kinds.Any()) return;
        var descriptors = new[] { UnheldStat, TemperCheck, NoGearKind, SharedId, NoWeaponAbility, ArmorCheck, RarityRules }.ToDictionary(d => d.Id);
        foreach (var problem in export.Problems)
        {
            context.ReportDiagnostic(Diagnostic.Create(descriptors[problem.Id], Location.None, [.. problem.Arguments]));
        }

        var kindList = kinds.ToList();
        var kindOf = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var slot in export.Slots)
        {
            var kind = GearKinds.OfSlot(kindList, slot.Name);
            if (kind == null) context.ReportDiagnostic(Diagnostic.Create(NoGearKind, Location.None, slot.Name));
            else kindOf[slot.Name] = kind;
            if (slot.Icon.Length == 0) context.ReportDiagnostic(Diagnostic.Create(NoSlotIcon, Location.None, slot.Name));
        }

        var source = new StringBuilder()
            .Append("// <auto-generated> by FellowshipSim.Codex.Generators from the game data")
            .Append(export.BuildDate != null ? $" of {export.BuildDate}" : "").Append(". </auto-generated>\n")
            .Append("#nullable enable\n")
            .Append("namespace ").Append(Namespace).Append(";\n\n")
            .Append("public static class GameGearData\n{\n")
            .Append("    public static IReadOnlyDictionary<GearKind, string> EmptySlotIcons { get; } = new Dictionary<GearKind, string>\n    {\n");
        foreach (var slot in export.Slots.Where(s => kindOf.ContainsKey(s.Name) && s.Icon.Length > 0).OrderBy(s => kindList.IndexOf(kindOf[s.Name])))
        {
            source.Append("        [GearKind.").Append(kindOf[slot.Name]).Append("] = ").Append(Literal(slot.Icon)).Append(",\n");
        }
        var heroes = export.Items.Where(i => kindOf.ContainsKey(i.Slot)).GroupBy(i => i.Hero).OrderBy(g => g.Key, StringComparer.Ordinal).ToList();
        source.Append("    };\n\n")
            .Append("    public static IReadOnlyDictionary<string, GearItem[]> Items { get; } = new Dictionary<string, GearItem[]>(StringComparer.OrdinalIgnoreCase)\n    {\n");
        foreach (var hero in heroes)
        {
            source.Append("        [").Append(Literal(hero.Key)).Append("] = ").Append(ItemsMethod(hero.Key)).Append("(),\n");
        }
        source.Append("    };\n");
        AppendLevels(source, export.Levels, kindList, kindOf);
        foreach (var hero in heroes)
        {
            foreach (var shared in hero.GroupBy(i => i.Id).Where(g => g.Count() > 1))
            {
                context.ReportDiagnostic(Diagnostic.Create(SharedId, Location.None, hero.Key, shared.Key, string.Join(", ", shared.Select(i => i.Name))));
            }
            source.Append("\n    private static GearItem[] ").Append(ItemsMethod(hero.Key)).Append("() =>\n    [\n");
            foreach (var item in hero.OrderBy(i => kindList.IndexOf(kindOf[i.Slot])).ThenBy(i => i.Name, StringComparer.Ordinal))
            {
                source.Append("        new(").Append(item.Id).Append(", ").Append(Literal(item.Name)).Append(", GearKind.").Append(kindOf[item.Slot])
                    .Append(", ").Append(item.Legendary ? CSharpKeywords.True : CSharpKeywords.False)
                    .Append(", ").Append(item.WeaponAbilityId).Append(", new(").Append(string.Join(", ", item.Weights)).Append("), ArmorType.").Append(item.ArmorType).Append(", [")
                    .Append(string.Join(", ", item.Dungeons.Select(Literal))).Append("], ").Append(Literal(item.Icon)).Append("),\n");
            }
            source.Append("    ];\n");
        }
        source.Append("}\n");
        context.AddSource("GameGearData.g.cs", SourceText.From(source.ToString(), Encoding.UTF8));
    }

    private static void AppendLevels(StringBuilder source, GearLevels levels, List<string> kindList, Dictionary<string, string> kindOf)
    {
        void Constant(string name, int value) => source.Append("\n    public const int ").Append(name).Append(" = ").Append(value).Append(";\n");
        void Values(string name, IEnumerable<int> values) =>
            source.Append("\n    public static IReadOnlyList<int> ").Append(name).Append(" { get; } = [").Append(string.Join(", ", values)).Append("];\n");
        void Table(string name, string key, string value, IEnumerable<string> rows)
        {
            source.Append("\n    public static IReadOnlyDictionary<").Append(key).Append(", ").Append(value).Append("> ").Append(name)
                .Append(" { get; } = new Dictionary<").Append(key).Append(", ").Append(value).Append(">\n    {\n");
            foreach (var row in rows) source.Append("        ").Append(row).Append(",\n");
            source.Append("    };\n");
        }
        int Order(string slot) => kindList.IndexOf(kindOf[slot]);

        Constant("ItemLevelStep", levels.Step);
        Constant("TopItemLevel", levels.Top);
        Constant("FirstLegendaryItemLevel", levels.FirstLegendary);
        Constant("TopLegendaryItemLevel", levels.TopLegendary);
        Constant("WeaponTreeItemLevel", levels.WeaponTree);
        Constant("NecklaceTreeItemLevel", levels.NecklaceTree);
        Values("StaminaPerTemper", levels.StaminaPerTemper);
        Values("StatEnchantRatings", levels.StatEnchantRatings);
        Table("RarityOfQuality", WholeType, RarityType, levels.Rarities.Select(r => $"[{r.Tier}] = GearRarity.{r.Name}"));
        Table("ModifierSlots", RarityType, WholeType, levels.Rarities.Select(r => $"[GearRarity.{r.Name}] = {r.ModifierSlots}"));
        Table("MaxTempers", RarityType, "int[]", levels.Rarities.Select(r => $"[GearRarity.{r.Name}] = [{string.Join(", ", r.MaxTempers)}]"));
        Table("ModifierItemLevels", "Customization.ModifierKind", WholeType, levels.Modifiers.Select(m => $"[Customization.ModifierKind.{m.Name}] = {m.ItemLevel}"));
        Table("FirstItemLevels", "GearKind", WholeType, levels.FirstOfSlot.OrderBy(f => Order(f.Name)).Select(f => $"[GearKind.{kindOf[f.Name]}] = {f.ItemLevel}"));
        Table("StatAmounts", "GearStatKey", "int[]", levels.Stats.OrderBy(r => Order(r.Slot))
            .Select(r => $"[new(GearKind.{kindOf[r.Slot]}, GearStatPool.{r.Pool}, {r.Weight})] = [{string.Join(", ", r.Amounts)}]"));
        Table("ArmorAmounts", "GearArmorKey", "int[]", levels.Armor.OrderBy(r => Order(r.Slot))
            .Select(r => $"[new(GearKind.{kindOf[r.Slot]}, ArmorType.{r.ArmorType})] = [{string.Join(", ", r.Amounts)}]"));
    }

    private static string ItemsMethod(string hero) => CreatureClassNames.PascalCase(hero) + "Items";

    private static string Literal(string value) => "\"" + value.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";
}
