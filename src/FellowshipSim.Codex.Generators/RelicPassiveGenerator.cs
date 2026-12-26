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
using static FellowshipSim.Codex.Generators.ExportMarkers;

namespace FellowshipSim.Codex.Generators;

[Generator(LanguageNames.CSharp)]
public sealed class RelicPassiveGenerator : IIncrementalGenerator
{
    private const string RelicPassiveType = "FellowshipSim.Core.Customization.RelicPassives.RelicPassive";
    private const string RelicPassiveNamespace = "FellowshipSim.Core.Customization.RelicPassives";
    private const string RelicItemType = "global::FellowshipSim.Core.Customization.RelicPassives.RelicItem";
    private const string RelicPassiveMarker = "\"$type\":\"relic-passive\"";
    private const string RelicPassiveItemsName = "RelicPassiveItems";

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

    private readonly record struct PassiveItem(int PassiveId, Item Item);

    private readonly record struct SharedSlotName(string Name, string Items);

    private sealed record Export(EquatableArray<Record> Records, EquatableArray<RelicSlotItem> RelicSlotItems, EquatableArray<HeroSegment> Segments, string? BuildDate);

    private sealed record Declared(string Namespace, string Name, EquatableArray<string> Members, EquatableArray<string> Fields, DeclaredTuning Tuning, Location? Location)
    {
        public bool Equals(Declared? other) => other != null && Namespace == other.Namespace && Name == other.Name && Members.Equals(other.Members)
            && Fields.Equals(other.Fields) && Tuning.Equals(other.Tuning);

        public override int GetHashCode() => HashCode.Combine(Namespace, Name);
    }

    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var export = context.AdditionalTextsProvider
            .Where(f => Path.GetFileName(f.Path) is ExportFiles.Entities or ExportFiles.Settings)
            .Collect()
            .Select((all, ct) => Read(all, ct));
        var declared = context.SyntaxProvider.CreateSyntaxProvider(
                static (node, _) => node is ClassDeclarationSyntax declaration && declaration.Modifiers.Any(SyntaxKind.PartialKeyword) && declaration.Parent is BaseNamespaceDeclarationSyntax
                    && NamespaceOf(declaration) is { } namespaceName && namespaceName.StartsWith(RelicPassiveNamespace, StringComparison.Ordinal),
                static (ctx, ct) => DeclaredOf(ctx, ct))
            .Where(static d => d != null)
            .Collect();
        context.RegisterSourceOutput(export.Combine(declared), (spc, pair) => Write(spc, pair.Left, pair.Right!));
    }

    private static string? NamespaceOf(SyntaxNode node)
    {
        for (var parent = node.Parent; parent != null; parent = parent.Parent)
        {
            if (parent is BaseNamespaceDeclarationSyntax namespaceDeclaration) return namespaceDeclaration.Name.ToString();
        }
        return null;
    }

    private static Declared? DeclaredOf(GeneratorSyntaxContext ctx, CancellationToken ct)
    {
        var node = (ClassDeclarationSyntax)ctx.Node;
        if (ctx.SemanticModel.GetDeclaredSymbol(node, ct) is not INamedTypeSymbol type) return null;
        var relicPassive = false;
        var members = new HashSet<string>(StringComparer.Ordinal) { type.Name };
        for (var t = type; t != null; t = t.BaseType)
        {
            if (!SymbolEqualityComparer.Default.Equals(t, type) && t.ToDisplayString() == RelicPassiveType) relicPassive = true;
            foreach (var member in t.GetMembers()) members.Add(member.Name);
        }
        if (!relicPassive) return null;
        return new Declared(NamespaceOf(node)!, type.Name, new([.. members.OrderBy(m => m, StringComparer.Ordinal)]), new([.. TuningNames.FieldsOf(type)]), DeclaredTuning.Of(type),
            node.Identifier.GetLocation());
    }

    private static Export Read(ImmutableArray<AdditionalText> files, CancellationToken ct)
    {
        var entities = files.FirstOrDefault(f => Path.GetFileName(f.Path) == ExportFiles.Entities)?.GetText(ct);
        var settings = files.FirstOrDefault(f => Path.GetFileName(f.Path) == ExportFiles.Settings)?.GetText(ct);

        string? buildDate = null;
        if (settings != null)
        {
            var file = JsonSerializer.Deserialize<SettingsFile>(settings.ToString(), EntityDocuments.Options);
            buildDate = file?.BuildDate?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        }

        var passives = new List<RelicPassiveDocument>();
        var items = new List<PassiveItem>();
        var allItems = new List<ItemDocument>();
        if (entities != null)
        {
            foreach (var line in entities.Lines)
            {
                ct.ThrowIfCancellationRequested();
                var text = line.ToString();
                var passive = text.Contains(RelicPassiveMarker);
                var item = text.Contains(ItemMarker);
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
                    case RelicPassiveDocument passiveDocument when (passiveDocument.Name ?? "").Trim().Length > 0:
                        passives.Add(passiveDocument);
                        break;
                    case ItemDocument itemDocument:
                        if (itemDocument.Grants is { Type: EntityType.RelicPassive } grants && (itemDocument.Name ?? "").Trim().Length > 0)
                        {
                            items.Add(new PassiveItem(grants.Id, new Item(itemDocument.Id, itemDocument.Name!.Trim(), itemDocument.Slot ?? "", UrlOf(itemDocument.Icon))));
                        }
                        allItems.Add(itemDocument);
                        break;
                }
            }
        }

        var records = new List<Record>();
        foreach (var passiveDocument in passives.OrderBy(p => p.Id))
        {
            var name = passiveDocument.Name!.Trim();
            var granting = items.Where(i => i.PassiveId == passiveDocument.Id).Select(i => i.Item).Distinct().OrderBy(i => i.Id).ToList();
            var fields = FieldsOf(passiveDocument);
            var keys = FieldTuning.KeysOf(passiveDocument, fields.Select(f => f.Field).OfType<string>(), passiveDocument);
            var merged = new HashSet<string>(keys.Values.SelectMany(k => k), StringComparer.Ordinal);
            records.Add(new Record(passiveDocument.Id, name, PascalCase(name), new([.. granting]),
                new([.. fields]),
                new([.. TuningsOf(passiveDocument).Where(t => !merged.Contains(t.Key))])));
        }
        var relicSlots = new HashSet<string>(items.Select(i => i.Item.Slot), StringComparer.Ordinal);
        var relicSlotItems = allItems.Where(i => i.Slot is { } slot && relicSlots.Contains(slot) && i.Icon is { Length: > 0 }).OrderBy(i => i.Id)
            .Select(i => new RelicSlotItem(i.Id, Textures.Url(i.Icon!), i.Grants is { Type: EntityType.RelicPassive } grant ? grant.Id : 0))
            .ToList();
        return new Export(new([.. records]), new([.. relicSlotItems]), HeroSegments.Of(entities, ct), buildDate);
    }

    private static List<Constant> FieldsOf(RelicPassiveDocument passive)
    {
        var fields = new List<Constant>();
        if (passive.Icon is { Length: > 0 } icon)
        {
            fields.Add(new Constant("RelicPassiveIcon", CSharpTypes.String, Literal(Textures.Url(icon))));
        }
        AddNumber(fields, "RelicPassiveCooldown", passive.Cooldown, "cooldown");
        if (passive.ProcRolls is [{ ProcsPerMinute: { } ppm }])
        {
            AddNumber(fields, "RelicPassiveProcsPerMinute", ppm);
        }
        return fields;
    }

    private static string UrlOf(string? texture) => texture is { Length: > 0 } ? Textures.Url(texture) : "";

    private static void AddNumber(List<Constant> fields, string name, double? value, string? field = null)
    {
        if (value is not { } number) return;
        var whole = number == Math.Floor(number) && Math.Abs(number) <= int.MaxValue;
        fields.Add(new Constant(name, whole ? CSharpTypes.Int : CSharpTypes.Double, whole ? ((int)number).ToString(CultureInfo.InvariantCulture) : Number(number), field));
    }

    private static List<TuningEntry> TuningsOf(RelicPassiveDocument passive) =>
        TuningNames.Entries(passive.Tuning, ValueOf);

    private static TuningLiteral? ValueOf(object? value)
    {
        if (value is not JsonElement element) return null;
        switch (element.ValueKind)
        {
            case JsonValueKind.Number:
                var raw = element.GetRawText();
                if (element.TryGetInt32(out var whole) && raw.IndexOfAny(['.', 'e', 'E']) < 0) return new TuningLiteral(CSharpTypes.Int, whole.ToString(CultureInfo.InvariantCulture), false);
                return new TuningLiteral(CSharpTypes.Double, Number(element.GetDouble()), false);
            case JsonValueKind.True:
            case JsonValueKind.False:
                return new TuningLiteral(CSharpTypes.Bool, element.ValueKind == JsonValueKind.True ? CSharpKeywords.True : CSharpKeywords.False, false);
            case JsonValueKind.String:
                return new TuningLiteral(CSharpTypes.String, Literal(element.GetString() ?? ""), false);
            default:
                return null;
        }
    }

    private static List<Constant> ItemsOf(Record record, List<SharedSlotName> shared)
    {
        var constants = new List<Constant>();
        foreach (var bySlot in record.Items.GroupBy(i => i.Slot))
        {
            var prefix = PascalCase(bySlot.Key) + "Item";
            var ids = bySlot.Select(i => i.Id).Distinct().ToList();
            var names = bySlot.Select(i => i.Name).Distinct().ToList();
            var icons = bySlot.Select(i => i.Icon).Distinct().ToList();
            if (ids.Count != 1 || names.Count != 1 || icons.Count != 1)
            {
                var all = string.Join(", ", bySlot.Select(i => $"item {i.Id} ({i.Name})"));
                shared.Add(new SharedSlotName(prefix + "Id", all));
                shared.Add(new SharedSlotName(prefix + "Name", all));
                shared.Add(new SharedSlotName(prefix + "Icon", all));
                continue;
            }
            var item = bySlot.First();
            constants.Add(new Constant(prefix + "Id", CSharpTypes.Int, item.Id.ToString(CultureInfo.InvariantCulture)));
            constants.Add(new Constant(prefix + "Name", CSharpTypes.String, Literal(item.Name)));
            if (item.Icon.Length > 0)
            {
                constants.Add(new Constant(prefix + "Icon", CSharpTypes.String, Literal(item.Icon)));
            }
        }
        return constants;
    }

    private static void Write(SourceProductionContext context, Export export, ImmutableArray<Declared> declared)
    {
        var byClass = export.Records.ToLookup(r => r.ClassName);
        var matched = new HashSet<int>();
        var classes = declared.GroupBy(d => new ClassKey(d.Namespace, d.Name)).Select(g => g.First()).Where(d => !d.Tuning.IsHandWritten).ToList();
        var classNames = new HashSet<string>(classes.Select(d => d.Namespace + "." + d.Name), StringComparer.Ordinal);
        foreach (var declaredClass in classes
                     .OrderBy(d => d.Namespace, StringComparer.Ordinal).ThenBy(d => d.Name, StringComparer.Ordinal))
        {
            var candidates = byClass[declaredClass.Name].ToList();
            if (candidates.Count == 0)
            {
                context.ReportDiagnostic(Diagnostic.Create(NoRecord, declaredClass.Location, declaredClass.Name));
                continue;
            }
            if (candidates.Count != 1)
            {
                context.ReportDiagnostic(Diagnostic.Create(SeveralRecords, declaredClass.Location, declaredClass.Name, string.Join(", ", candidates.Select(r => r.Id))));
                continue;
            }

            var record = candidates[0];
            matched.Add(record.Id);
            var members = new HashSet<string>(declaredClass.Members, StringComparer.Ordinal);
            var all = new List<Constant>
            {
                new("RelicPassiveId", CSharpTypes.Int, record.Id.ToString(CultureInfo.InvariantCulture)),
                new("RelicPassiveName", CSharpTypes.String, Literal(record.Name)),
            };
            all.AddRange(record.Fields);
            var sharedSlots = new List<SharedSlotName>();
            all.AddRange(ItemsOf(record, sharedSlots));
            foreach (var (name, items) in sharedSlots)
            {
                context.ReportDiagnostic(Diagnostic.Create(SharedName, declaredClass.Location, record.Id, items, name));
            }
            var shared = new List<SharedTuningName>();
            var tunings = TuningNames.Of(record.Tunings, export.Segments, [], shared);
            TuningNames.Report(context, declaredClass.Location, declaredClass.Name, $"relic passive {record.Id}", shared, declaredClass.Fields, tunings);

            var source = new StringBuilder()
                .Append("// <auto-generated> by FellowshipSim.Codex.Generators from the game data")
                .Append(export.BuildDate != null ? $" of {export.BuildDate}" : "").Append(". </auto-generated>\n")
                .Append("#nullable enable\n")
                .Append("namespace ").Append(declaredClass.Namespace).Append(";\n\n")
                .Append("partial class ").Append(declaredClass.Name).Append("\n{\n");
            var first = true;
            foreach (var constant in all)
            {
                if (members.Contains(constant.Name))
                {
                    context.ReportDiagnostic(Diagnostic.Create(DeclaredName, declaredClass.Location, declaredClass.Name, constant.Name, record.Id));
                    continue;
                }
                if (!first) source.Append('\n');
                first = false;
                source.Append("    public const ").Append(constant.Type).Append(' ').Append(constant.Name).Append(" = ").Append(constant.Literal).Append(";\n");
            }
            if (members.Contains(RelicPassiveItemsName))
            {
                context.ReportDiagnostic(Diagnostic.Create(DeclaredName, declaredClass.Location, declaredClass.Name, RelicPassiveItemsName, record.Id));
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
                if (members.Contains(TuningNames.ConstantsName))
                {
                    context.ReportDiagnostic(Diagnostic.Create(DeclaredName, declaredClass.Location, declaredClass.Name, TuningNames.ConstantsName, record.Id));
                }
                else
                {
                    TuningNames.Write(source, tunings, false, !first);
                }
            }
            TuningNames.WriteTuned(context, source, DeclaredName, declaredClass.Location, declaredClass.Name, record.Id, declaredClass.Tuning,
                declaredClass.Tuning.Hides(classNames),
                all.Where(c => !members.Contains(c.Name)).Select(c => new TuningField(c.Name, c.Type)),
                members.Contains(TuningNames.ConstantsName) ? [] : tunings);
            source.Append("}\n");
            context.AddSource($"RelicPassives.{declaredClass.Name}.g.cs", SourceText.From(source.ToString(), Encoding.UTF8));
        }

        context.AddSource("GameIcons.g.cs", SourceText.From(GameTables.Write("GameIcons",
        [
            new GameTable("RelicItems", CSharpTypes.Int, CSharpTypes.String, false,
                new([.. export.RelicSlotItems.Where(i => !matched.Contains(i.PassiveId))
                    .Select(i => new TableEntry(i.Id.ToString(CultureInfo.InvariantCulture), Literal(i.Icon)))])),
        ], export.BuildDate), Encoding.UTF8));
    }

    private static string PascalCase(string name)
    {
        var result = new StringBuilder();
        var start = true;
        foreach (var character in name)
        {
            if (char.IsLetterOrDigit(character))
            {
                result.Append(start ? char.ToUpperInvariant(character) : character);
                start = false;
            }
            else if (character != '\'') start = true;
        }
        return result.ToString();
    }

    private static string Literal(string value) => "\"" + value.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";

    private static string Number(double value) => value.ToString("R", CultureInfo.InvariantCulture);
}
