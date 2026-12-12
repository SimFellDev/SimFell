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

namespace FellowshipSim.Codex.Generators;

[Generator(LanguageNames.CSharp)]
public sealed class ItemGenerator : IIncrementalGenerator
{
    private const string EntitiesName = "entities.jsonl";
    private const string SettingsName = "settings.json";
    private const string GearKindType = "FellowshipSim.Core.Import.GearKind";
    private const string Namespace = "FellowshipSim.Core.Import";

    private const int StaminaIndex = 0;
    private const int PrimaryAttributeIndex = 1;
    private const int CritChanceIndex = 2;
    private const int ExpertiseIndex = 3;
    private const int HasteIndex = 4;
    private const int SpiritIndex = 5;
    private const int StatCount = 6;
    private const int IgnoredStatIndex = -1;
    private const int UnheldStatIndex = -2;
    private const string StaminaStat = "Stamina";
    private const string CritChanceStat = "CritChance";
    private const string ExpertiseStat = "Expertise";
    private const string HasteStat = "Haste";
    private const string SpiritStat = "Spirit";
    private const string ArmorStat = "Armor";
    private const string ItemMarker = "\"$type\":\"item\"";
    private const string WeaponPowerMarker = "\"$type\":\"weapon-power\"";

    private static readonly DiagnosticDescriptor UnheldStat = new(
        "CODEX040", "An item has a stat no build holds",
        "Item {0} ({1}) of {2} has the stat {3}, and no build holds it", "Codex", DiagnosticSeverity.Error, true);

    private static readonly DiagnosticDescriptor TemperCheck = new(
        "CODEX041", "An item at its most tempers has other stats than its untempered stats and the tempers",
        "Item {0} ({1}) of {2} at its most tempers has the stats {3}, and its untempered stats and the tempers are {4}", "Codex", DiagnosticSeverity.Error, true);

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

    private sealed record Item(string Hero, int Id, string Name, string Slot, int ItemLevel, int MaxTempers, int StaminaPerTemper, bool Legendary,
        int WeaponAbilityId, EquatableArray<int> Stats, EquatableArray<string> Dungeons, string Icon);

    private sealed record Slot(string Name, string Icon);

    private sealed record Problem(string Id, EquatableArray<string> Arguments);

    private sealed record Export(EquatableArray<Item> Items, EquatableArray<Slot> Slots, EquatableArray<Problem> Problems, string? BuildDate);

    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var export = context.AdditionalTextsProvider
            .Where(f => Path.GetFileName(f.Path) is EntitiesName or SettingsName)
            .Collect()
            .Select((all, ct) => Read(all, ct));
        var kinds = context.CompilationProvider.Select((compilation, _) =>
            compilation.GetTypeByMetadataName(GearKindType) is { TypeKind: TypeKind.Enum } type
                ? new EquatableArray<string>([.. type.GetMembers().OfType<IFieldSymbol>().Where(f => f.HasConstantValue)
                    .OrderBy(f => Convert.ToInt64(f.ConstantValue, CultureInfo.InvariantCulture)).Select(f => f.Name)])
                : new EquatableArray<string>([]));
        context.RegisterSourceOutput(export.Combine(kinds), (spc, pair) => Write(spc, pair.Left, pair.Right));
    }

    private static Export? Read(ImmutableArray<AdditionalText> files, CancellationToken ct)
    {
        var entities = files.FirstOrDefault(f => Path.GetFileName(f.Path) == EntitiesName)?.GetText(ct);
        var settingsText = files.FirstOrDefault(f => Path.GetFileName(f.Path) == SettingsName)?.GetText(ct);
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
        foreach (var document in documents)
        {
            ct.ThrowIfCancellationRequested();
            if (document.EnabledInGame is false || document.Hero is not { } heroOf || document.Slot is not { } slot || !wearable.Contains(slot)) continue;
            var dungeons = (document.Sources ?? []).Where(s => s.Kind == SourceKind.Dungeon).Select(s => s.Name).ToList();
            if (dungeons.Count == 0 && document.Grants is not { Type: EntityType.RelicPassive }) continue;

            var hero = heroOf.ToString();
            var name = (document.Name ?? "").Trim();
            var id = document.Id.ToString(CultureInfo.InvariantCulture);
            var level = export.DropItemLevel(document);
            var maxTempers = export.MaxUpgrades(document, new ItemScaling { ItemLevel = level }) ?? 0;
            var staminaPerTemper = (int)Math.Round(Tempering.StaminaMultiplier(settings.Items, level));
            var stats = StatsOf(export, document, level, 0, hero, problems);
            if (stats == null) continue;
            if (maxTempers > 0 && StatsOf(export, document, level, maxTempers, hero, problems) is { } most)
            {
                int[] expected = [.. stats.Select((s, i) => s == 0 ? 0 : s + maxTempers * (i == StaminaIndex ? staminaPerTemper : 1))];
                if (!most.SequenceEqual(expected))
                {
                    problems.Add(new Problem(TemperCheck.Id, new([id, name, hero, $"[{string.Join(", ", most)}]", $"[{string.Join(", ", expected)}]"])));
                }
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
            items.Add(new Item(hero, document.Id, name, slot, level, maxTempers, staminaPerTemper, document.Rarity == Rarity.Legendary, weaponAbility,
                new([.. stats]), new([.. dungeons]), icon));
        }
        return new Export(new([.. items]), new([.. slots]), new([.. problems]), buildDate);
    }

    private static int[]? StatsOf(FellowshipExport export, ItemDocument item, int level, int tempers, string hero, List<Problem> problems)
    {
        var stats = new int[StatCount];
        foreach (var line in export.Stats(item, new ItemScaling { ItemLevel = level, Upgrades = tempers }))
        {
            var at = line.Stat switch
            {
                StaminaStat => StaminaIndex,
                CritChanceStat => CritChanceIndex,
                ExpertiseStat => ExpertiseIndex,
                HasteStat => HasteIndex,
                SpiritStat => SpiritIndex,
                ArmorStat => IgnoredStatIndex,
                { } stat when export.PrimaryAttributes.Contains(stat) => PrimaryAttributeIndex,
                _ => UnheldStatIndex,
            };
            if (at == UnheldStatIndex)
            {
                problems.Add(new Problem(UnheldStat.Id, new([item.Id.ToString(CultureInfo.InvariantCulture), (item.Name ?? "").Trim(), hero, line.Stat ?? line.DisplayName])));
                return null;
            }
            if (at >= 0) stats[at] += (int)line.Value;
        }
        return stats;
    }

    private static void Write(SourceProductionContext context, Export? export, EquatableArray<string> kinds)
    {
        if (export == null || !kinds.Any()) return;
        var descriptors = new[] { UnheldStat, TemperCheck, NoGearKind, SharedId, NoWeaponAbility }.ToDictionary(d => d.Id);
        foreach (var problem in export.Problems)
        {
            context.ReportDiagnostic(Diagnostic.Create(descriptors[problem.Id], Location.None, [.. problem.Arguments]));
        }

        var kindList = kinds.ToList();
        var kindOf = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var slot in export.Slots)
        {
            var kind = kindList.Contains(slot.Name) ? slot.Name : kindList.FirstOrDefault(k => k + "s" == slot.Name);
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
                    .Append(", ").Append(item.ItemLevel).Append(", ").Append(item.MaxTempers).Append(", ").Append(item.StaminaPerTemper).Append(", ").Append(item.Legendary ? "true" : "false")
                    .Append(", ").Append(item.WeaponAbilityId).Append(", new(").Append(string.Join(", ", item.Stats)).Append("), [")
                    .Append(string.Join(", ", item.Dungeons.Select(Literal))).Append("], ").Append(Literal(item.Icon)).Append("),\n");
            }
            source.Append("    ];\n");
        }
        source.Append("}\n");
        context.AddSource("GameGearData.g.cs", SourceText.From(source.ToString(), Encoding.UTF8));
    }

    private static string ItemsMethod(string hero) => CreatureClassNames.PascalCase(hero) + "Items";

    private static string Literal(string value) => "\"" + value.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";
}
