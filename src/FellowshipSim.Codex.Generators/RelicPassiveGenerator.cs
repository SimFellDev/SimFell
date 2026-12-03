using System.Collections.Immutable;
using System.Globalization;
using System.Text;
using System.Text.Json;
using Fellowship.SDK;
using Fellowship.SDK.Documents;
using Fellowship.SDK.Models;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace FellowshipSim.Codex.Generators;

[Generator(LanguageNames.CSharp)]
public sealed class RelicPassiveGenerator : IIncrementalGenerator
{
    private const string EntitiesName = "entities.jsonl";
    private const string SettingsName = "settings.json";
    private const string RelicPassiveType = "FellowshipSim.Core.Customization.RelicPassives.RelicPassive";
    private const string RelicPassiveNamespace = "FellowshipSim.Core.Customization.RelicPassives";
    private const string RelicItemType = "global::FellowshipSim.Core.Customization.RelicPassives.RelicItem";

    private static readonly DiagnosticDescriptor NoRecord = new(
        "CODEX026", "A partial relic passive class names no relic passive record",
        "The partial class {0} names no relic passive record in the game data", "Codex", DiagnosticSeverity.Error, true);

    private static readonly DiagnosticDescriptor SeveralRecords = new(
        "CODEX027", "A partial relic passive class names several relic passive records",
        "The partial class {0} names the relic passive records {1} in the game data", "Codex", DiagnosticSeverity.Error, true);

    private static readonly DiagnosticDescriptor SharedName = new(
        "CODEX028", "A relic passive's slot has several items",
        "Relic passive {0} has items {1} in one slot; the class has no constant {2}", "Codex", DiagnosticSeverity.Warning, true);

    private static readonly DiagnosticDescriptor DeclaredName = new(
        "CODEX029", "A relic passive constant's name is a member of the class",
        "The class {0} or a base class has a member {1}, and {1} is a constant of relic passive {2}; rename the member", "Codex", DiagnosticSeverity.Error, true);

    private sealed record Constant(string Name, string Type, string Literal, string? Field = null);

    private sealed record Item(int Id, string Name, string Slot, string Icon);

    private sealed record Record(int Id, string Name, string ClassName, EquatableArray<Item> Items, EquatableArray<Constant> Fields,
        EquatableArray<TuningEntry> Tunings);

    private sealed record RelicSlotItem(int Id, string Icon, int PassiveId);

    private sealed record Export(EquatableArray<Record> Records, EquatableArray<RelicSlotItem> RelicSlotItems, EquatableArray<HeroSegment> Segments, string? BuildDate);

    private sealed record Declared(string Namespace, string Name, EquatableArray<string> Members, EquatableArray<string> Fields, Location? Location)
    {
        public bool Equals(Declared? other) => other != null && Namespace == other.Namespace && Name == other.Name && Members.Equals(other.Members)
            && Fields.Equals(other.Fields);

        public override int GetHashCode() => (Namespace, Name).GetHashCode();
    }

    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var export = context.AdditionalTextsProvider
            .Where(f => Path.GetFileName(f.Path) is EntitiesName or SettingsName)
            .Collect()
            .Select((all, ct) => Read(all, ct));
        var declared = context.SyntaxProvider.CreateSyntaxProvider(
                static (node, _) => node is ClassDeclarationSyntax c && c.Modifiers.Any(SyntaxKind.PartialKeyword) && c.Parent is BaseNamespaceDeclarationSyntax
                    && NamespaceOf(c) is { } ns && ns.StartsWith(RelicPassiveNamespace, StringComparison.Ordinal),
                static (ctx, ct) => DeclaredOf(ctx, ct))
            .Where(static d => d != null)
            .Collect();
        context.RegisterSourceOutput(export.Combine(declared), (spc, pair) => Write(spc, pair.Left, pair.Right!));
    }

    private static string? NamespaceOf(SyntaxNode node)
    {
        for (var parent = node.Parent; parent != null; parent = parent.Parent)
        {
            if (parent is BaseNamespaceDeclarationSyntax ns) return ns.Name.ToString();
        }
        return null;
    }

    private static Declared? DeclaredOf(GeneratorSyntaxContext ctx, CancellationToken ct)
    {
        var node = (ClassDeclarationSyntax)ctx.Node;
        if (ctx.SemanticModel.GetDeclaredSymbol(node, ct) is not INamedTypeSymbol type) return null;
        bool relicPassive = false;
        var members = new HashSet<string>(StringComparer.Ordinal) { type.Name };
        for (var t = type; t != null; t = t.BaseType)
        {
            if (!SymbolEqualityComparer.Default.Equals(t, type) && t.ToDisplayString() == RelicPassiveType) relicPassive = true;
            foreach (var member in t.GetMembers()) members.Add(member.Name);
        }
        if (!relicPassive) return null;
        return new Declared(NamespaceOf(node)!, type.Name, new([.. members.OrderBy(m => m, StringComparer.Ordinal)]), new([.. TuningNames.FieldsOf(type)]),
            node.Identifier.GetLocation());
    }

    private static Export Read(ImmutableArray<AdditionalText> files, CancellationToken ct)
    {
        var entities = files.FirstOrDefault(f => Path.GetFileName(f.Path) == EntitiesName)?.GetText(ct);
        var settings = files.FirstOrDefault(f => Path.GetFileName(f.Path) == SettingsName)?.GetText(ct);

        string? buildDate = null;
        if (settings != null)
        {
            var file = JsonSerializer.Deserialize<SettingsFile>(settings.ToString(), EntityDocuments.Options);
            buildDate = file?.BuildDate?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        }

        var passives = new List<RelicPassiveDocument>();
        var items = new List<(int PassiveId, Item Item)>();
        var allItems = new List<ItemDocument>();
        if (entities != null)
        {
            foreach (var line in entities.Lines)
            {
                ct.ThrowIfCancellationRequested();
                string text = line.ToString();
                bool passive = text.Contains("\"$type\":\"relic-passive\"");
                bool item = text.Contains("\"$type\":\"item\"");
                if (!passive && !item) continue;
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
                    case RelicPassiveDocument p when (p.Name ?? "").Trim().Length > 0:
                        passives.Add(p);
                        break;
                    case ItemDocument i:
                        if (i.Grants is { Type: EntityType.RelicPassive } grants && (i.Name ?? "").Trim().Length > 0)
                        {
                            items.Add((grants.Id, new Item(i.Id, i.Name!.Trim(), i.Slot ?? "", UrlOf(i.Icon))));
                        }
                        allItems.Add(i);
                        break;
                }
            }
        }

        var records = new List<Record>();
        foreach (var p in passives.OrderBy(p => p.Id))
        {
            string name = p.Name!.Trim();
            var granting = items.Where(i => i.PassiveId == p.Id).Select(i => i.Item).Distinct().OrderBy(i => i.Id).ToList();
            var fields = FieldsOf(p);
            var keys = FieldTuning.KeysOf(p, fields.Select(f => f.Field).OfType<string>(), p);
            var merged = new HashSet<string>(keys.Values.SelectMany(k => k), StringComparer.Ordinal);
            records.Add(new Record(p.Id, name, PascalCase(name), new([.. granting]),
                new([.. fields]),
                new([.. TuningsOf(p).Where(t => !merged.Contains(t.Key))])));
        }
        var relicSlots = new HashSet<string>(items.Select(i => i.Item.Slot), StringComparer.Ordinal);
        var relicSlotItems = allItems.Where(i => i.Slot is { } slot && relicSlots.Contains(slot) && i.Icon is { Length: > 0 }).OrderBy(i => i.Id)
            .Select(i => new RelicSlotItem(i.Id, Textures.Url(i.Icon!), i.Grants is { Type: EntityType.RelicPassive } g ? g.Id : 0))
            .ToList();
        return new Export(new([.. records]), new([.. relicSlotItems]), HeroSegments.Of(entities, ct), buildDate);
    }

    private static List<Constant> FieldsOf(RelicPassiveDocument p)
    {
        var fields = new List<Constant>();
        if (p.Icon is { Length: > 0 } icon)
        {
            fields.Add(new Constant("RelicPassiveIcon", "string", Literal(Textures.Url(icon))));
        }
        AddNumber(fields, "RelicPassiveCooldown", p.Cooldown, "cooldown");
        if (p.ProcRolls is [{ ProcsPerMinute: { } ppm }])
        {
            AddNumber(fields, "RelicPassiveProcsPerMinute", ppm);
        }
        return fields;
    }

    private static string UrlOf(string? texture) => texture is { Length: > 0 } ? Textures.Url(texture) : "";

    private static void AddNumber(List<Constant> fields, string name, double? value, string? field = null)
    {
        if (value is not { } v) return;
        bool whole = v == Math.Floor(v) && Math.Abs(v) <= int.MaxValue;
        fields.Add(new Constant(name, whole ? "int" : "double", whole ? ((int)v).ToString(CultureInfo.InvariantCulture) : Number(v), field));
    }

    private static List<TuningEntry> TuningsOf(RelicPassiveDocument p) =>
        TuningNames.Entries(p.Tuning, v => ValueOf(v) is { } value ? (value.Type, value.Literal, false) : null);

    private static (string Type, string Literal)? ValueOf(object? value)
    {
        if (value is not JsonElement element) return null;
        switch (element.ValueKind)
        {
            case JsonValueKind.Number:
                string raw = element.GetRawText();
                if (element.TryGetInt32(out int whole) && raw.IndexOfAny(['.', 'e', 'E']) < 0) return ("int", whole.ToString(CultureInfo.InvariantCulture));
                return ("double", Number(element.GetDouble()));
            case JsonValueKind.True:
            case JsonValueKind.False:
                return ("bool", element.ValueKind == JsonValueKind.True ? "true" : "false");
            case JsonValueKind.String:
                return ("string", Literal(element.GetString() ?? ""));
            default:
                return null;
        }
    }

    private static List<Constant> ItemsOf(Record record, List<(string Name, string Items)> shared)
    {
        var constants = new List<Constant>();
        foreach (var bySlot in record.Items.GroupBy(i => i.Slot))
        {
            string prefix = PascalCase(bySlot.Key) + "Item";
            var ids = bySlot.Select(i => i.Id).Distinct().ToList();
            var names = bySlot.Select(i => i.Name).Distinct().ToList();
            var icons = bySlot.Select(i => i.Icon).Distinct().ToList();
            if (ids.Count != 1 || names.Count != 1 || icons.Count != 1)
            {
                string all = string.Join(", ", bySlot.Select(i => $"item {i.Id} ({i.Name})"));
                shared.Add((prefix + "Id", all));
                shared.Add((prefix + "Name", all));
                shared.Add((prefix + "Icon", all));
                continue;
            }
            var item = bySlot.First();
            constants.Add(new Constant(prefix + "Id", "int", item.Id.ToString(CultureInfo.InvariantCulture)));
            constants.Add(new Constant(prefix + "Name", "string", Literal(item.Name)));
            if (item.Icon.Length > 0)
            {
                constants.Add(new Constant(prefix + "Icon", "string", Literal(item.Icon)));
            }
        }
        return constants;
    }

    private static void Write(SourceProductionContext context, Export export, ImmutableArray<Declared> declared)
    {
        var byClass = export.Records.ToLookup(r => r.ClassName);
        var matched = new HashSet<int>();
        foreach (var d in declared.GroupBy(d => (d.Namespace, d.Name)).Select(g => g.First())
                     .OrderBy(d => d.Namespace, StringComparer.Ordinal).ThenBy(d => d.Name, StringComparer.Ordinal))
        {
            var candidates = byClass[d.Name].ToList();
            if (candidates.Count == 0)
            {
                context.ReportDiagnostic(Diagnostic.Create(NoRecord, d.Location, d.Name));
                continue;
            }
            if (candidates.Count != 1)
            {
                context.ReportDiagnostic(Diagnostic.Create(SeveralRecords, d.Location, d.Name, string.Join(", ", candidates.Select(r => r.Id))));
                continue;
            }

            var record = candidates[0];
            matched.Add(record.Id);
            var members = new HashSet<string>(d.Members, StringComparer.Ordinal);
            var all = new List<Constant>
            {
                new("RelicPassiveId", "int", record.Id.ToString(CultureInfo.InvariantCulture)),
                new("RelicPassiveName", "string", Literal(record.Name)),
            };
            all.AddRange(record.Fields);
            var sharedSlots = new List<(string Name, string Items)>();
            all.AddRange(ItemsOf(record, sharedSlots));
            foreach (var (name, items) in sharedSlots)
            {
                context.ReportDiagnostic(Diagnostic.Create(SharedName, d.Location, record.Id, items, name));
            }
            var shared = new List<(string Name, string First, string Second)>();
            var tunings = TuningNames.Of(record.Tunings, export.Segments, [], shared);
            TuningNames.Report(context, d.Location, d.Name, $"relic passive {record.Id}", shared, d.Fields, tunings);

            var source = new StringBuilder()
                .Append("// <auto-generated> by FellowshipSim.Codex.Generators from the game data")
                .Append(export.BuildDate != null ? $" of {export.BuildDate}" : "").Append(". </auto-generated>\n")
                .Append("#nullable enable\n")
                .Append("namespace ").Append(d.Namespace).Append(";\n\n")
                .Append("partial class ").Append(d.Name).Append("\n{\n");
            bool first = true;
            foreach (var constant in all)
            {
                if (members.Contains(constant.Name))
                {
                    context.ReportDiagnostic(Diagnostic.Create(DeclaredName, d.Location, d.Name, constant.Name, record.Id));
                    continue;
                }
                if (!first) source.Append('\n');
                first = false;
                source.Append("    public const ").Append(constant.Type).Append(' ').Append(constant.Name).Append(" = ").Append(constant.Literal).Append(";\n");
            }
            if (members.Contains("RelicPassiveItems"))
            {
                context.ReportDiagnostic(Diagnostic.Create(DeclaredName, d.Location, d.Name, "RelicPassiveItems", record.Id));
            }
            else
            {
                if (!first) source.Append('\n');
                source.Append("    public static readonly ").Append(RelicItemType).Append("[] RelicPassiveItems =\n    [\n");
                foreach (var item in record.Items)
                {
                    source.Append("        new(").Append(item.Id).Append(", ").Append(Literal(item.Name)).Append(", ")
                        .Append(item.Icon.Length > 0 ? Literal(item.Icon) : "null").Append("),\n");
                }
                source.Append("    ];\n");
                first = false;
            }
            if (tunings.Count > 0)
            {
                if (members.Contains("Constants"))
                {
                    context.ReportDiagnostic(Diagnostic.Create(DeclaredName, d.Location, d.Name, "Constants", record.Id));
                }
                else
                {
                    TuningNames.Write(source, tunings, false, !first);
                }
            }
            source.Append("}\n");
            context.AddSource($"RelicPassives.{d.Name}.g.cs", SourceText.From(source.ToString(), Encoding.UTF8));
        }

        context.AddSource("GameIcons.g.cs", SourceText.From(GameTables.Write("GameIcons",
        [
            new GameTable("RelicItems", "int", "string", false,
                new([.. export.RelicSlotItems.Where(i => !matched.Contains(i.PassiveId))
                    .Select(i => new TableEntry(i.Id.ToString(CultureInfo.InvariantCulture), Literal(i.Icon)))])),
        ], export.BuildDate), Encoding.UTF8));
    }

    private static string PascalCase(string name)
    {
        var result = new StringBuilder();
        bool start = true;
        foreach (char c in name)
        {
            if (char.IsLetterOrDigit(c))
            {
                result.Append(start ? char.ToUpperInvariant(c) : c);
                start = false;
            }
            else if (c != '\'') start = true;
        }
        return result.ToString();
    }

    private static string Literal(string value) => "\"" + value.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";

    private static string Number(double value) => value.ToString("R", CultureInfo.InvariantCulture);
}
