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
public sealed class LegendaryGenerator : IIncrementalGenerator
{
    private const string Namespace = "FellowshipSim.Core.Customization.Legendaries";
    private const string LegendaryPowerMarker = "\"$type\":\"legendary-power\"";
    private const string LegendaryPowerGrantMarker = "\"grants\":{\"type\":\"legendary-power\"";
    private const string LegendaryRarityMarker = "\"rarity\":\"Legendary\"";

    private static readonly DiagnosticDescriptor NoPower = new(
        "CODEX003", "A legendary class names no legendary power",
        "The partial class {0} names no legendary power of the game data", "Codex", DiagnosticSeverity.Error, true);

    private static readonly DiagnosticDescriptor SeveralHeroes = new(
        "CODEX005", "A legendary power's items name several heroes",
        "The items granting legendary power {0} name the heroes {1}", "Codex", DiagnosticSeverity.Error, true);

    private static readonly DiagnosticDescriptor DeclaredName = new(
        "CODEX062", "A legendary's tuning member is a member of the class",
        "The class {0} or a base class has a member {1}, and {1} is a tuning member of legendary power {2}; rename the member", "Codex", DiagnosticSeverity.Error, true);

    private sealed record Item(int Id, string Slot, string Hero, string Icon);

    private sealed record Power(int Id, string Name, string Icon, string ClassName, EquatableArray<Item> Items, EquatableArray<TuningEntry> Tunings);

    private sealed record Export(EquatableArray<Power> Powers, EquatableArray<TableEntry> PowerIcons, EquatableArray<GameTable> ItemTables,
        EquatableArray<GameTable> HeroTables, EquatableArray<HeroSegment> Segments, string? BuildDate);

    private sealed record Declared(string Name, EquatableArray<string> Fields, DeclaredTuning Tuning, Location? Location)
    {
        public bool Equals(Declared? other) => other != null && Name == other.Name && Fields.Equals(other.Fields) && Tuning.Equals(other.Tuning);

        public override int GetHashCode() => Name.GetHashCode();
    }

    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var export = context.AdditionalTextsProvider
            .Where(f => Path.GetFileName(f.Path) is ExportFiles.Entities or ExportFiles.Settings)
            .Collect()
            .Select((all, ct) => Read(all, ct));
        var declared = context.SyntaxProvider.CreateSyntaxProvider(
                static (node, _) => node is ClassDeclarationSyntax declaration && declaration.Modifiers.Any(SyntaxKind.PartialKeyword)
                    && declaration.Parent is BaseNamespaceDeclarationSyntax && NamespaceOf(declaration) == Namespace,
                static (ctx, ct) => DeclaredOf(ctx, ct))
            .Where(static d => d != null)
            .Collect();
        context.RegisterSourceOutput(export.Combine(declared), (spc, pair) => Write(spc, pair.Left, pair.Right!));
    }

    private static Declared? DeclaredOf(GeneratorSyntaxContext ctx, CancellationToken ct)
    {
        if (ctx.SemanticModel.GetDeclaredSymbol((ClassDeclarationSyntax)ctx.Node, ct) is not INamedTypeSymbol type) return null;
        return new Declared(type.Name, new([.. TuningNames.FieldsOf(type)]), DeclaredTuning.Of(type), ctx.Node.GetLocation());
    }

    private static string? NamespaceOf(SyntaxNode node)
    {
        for (var parent = node.Parent; parent != null; parent = parent.Parent)
        {
            if (parent is BaseNamespaceDeclarationSyntax namespaceDeclaration) return namespaceDeclaration.Name.ToString();
        }
        return null;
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

        var powers = new List<LegendaryPowerDocument>();
        var items = new List<ItemDocument>();
        var legendaryItems = new List<ItemDocument>();
        var heroes = new List<string>();
        if (entities != null)
        {
            foreach (var line in entities.Lines)
            {
                ct.ThrowIfCancellationRequested();
                var text = line.ToString();
                var power = text.Contains(LegendaryPowerMarker);
                var hero = text.Contains(HeroMarker);
                var item = text.Contains(ItemMarker)
                    && (text.Contains(LegendaryPowerGrantMarker) || text.Contains(LegendaryRarityMarker));
                if (!power && !hero && !item) continue;
                try
                {
                    switch (JsonSerializer.Deserialize<EntityDocument>(text, EntityDocuments.Options))
                    {
                        case LegendaryPowerDocument powerDocument:
                            powers.Add(powerDocument);
                            break;
                        case HeroDocument heroDocument when (heroDocument.Name ?? "").Length > 0:
                            heroes.Add(heroDocument.Name!);
                            break;
                        case ItemDocument itemDocument:
                            if (itemDocument.Grants is { Type: EntityType.LegendaryPower }) items.Add(itemDocument);
                            if (itemDocument.Rarity == Rarity.Legendary && itemDocument.Hero != null) legendaryItems.Add(itemDocument);
                            break;
                    }
                }
                catch (JsonException)
                {
                }
            }
        }

        var itemIcons = legendaryItems.Where(i => i.Icon is { Length: > 0 })
            .Select(i => new TableEntry(Literal($"{i.Hero}:{i.Id}"), Literal(Textures.Url(i.Icon!))))
            .OrderBy(e => e.Key, StringComparer.Ordinal);
        var legendaries = heroes.OrderBy(h => h, StringComparer.Ordinal).Select(h => new TableEntry(Literal(h),
            "new global::System.Collections.Generic.Dictionary<int, string>\n        {\n"
            + string.Concat(legendaryItems.Where(i => i.Hero.ToString() == h && i.Grants?.Name is { Length: > 0 })
                .GroupBy(i => i.Id).Select(g => g.First()).OrderBy(i => i.Id)
                .Select(i => $"            [{i.Id.ToString(CultureInfo.InvariantCulture)}] = {Literal(i.Grants!.Name!)},\n"))
            + "        }"));
        var powerIcons = powers.OrderBy(p => p.Id).Where(p => p.Icon is { Length: > 0 })
            .Select(p => new TableEntry(p.Id.ToString(CultureInfo.InvariantCulture), Literal(Textures.Url(p.Icon!))));

        var result = new List<Power>();
        foreach (var powerDocument in powers.OrderBy(p => p.Id))
        {
            var name = (powerDocument.Name ?? "").Trim();
            var granting = items.Where(i => i.Grants!.Id == powerDocument.Id).OrderBy(i => i.Id)
                .Select(i => new Item(i.Id, i.Slot ?? "", i.Hero?.ToString() ?? "", UrlOf(i.Icon)))
                .ToList();
            if (name.Length == 0 || granting.Count == 0) continue;
            result.Add(new Power(powerDocument.Id, name, UrlOf(powerDocument.Icon), PascalCase(name), new([.. granting]), new([.. TuningsOf(powerDocument)])));
        }
        return new Export(new([.. result]), new([.. powerIcons]),
            new([new GameTable("LegendaryItems", CSharpTypes.String, CSharpTypes.String, true, new([.. itemIcons]))]),
            new([new GameTable("Legendaries", CSharpTypes.String,
                "global::System.Collections.Generic.IReadOnlyDictionary<int, string>", true, new([.. legendaries]))]),
            HeroSegments.Of(entities, ct), buildDate);
    }

    private static string UrlOf(string? texture) => texture is { Length: > 0 } ? Textures.Url(texture) : "";

    private static List<TuningEntry> TuningsOf(LegendaryPowerDocument power) =>
        TuningNames.Entries(power.Tuning, ValueOf);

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

    private static void Write(SourceProductionContext context, Export export, ImmutableArray<Declared> declared)
    {
        var classes = declared.Where(d => !d.Tuning.IsHandWritten).GroupBy(d => d.Name).ToDictionary(g => g.Key, g => g.First());
        var powers = export.Powers.ToDictionary(p => p.ClassName);
        var classNames = new HashSet<string>(classes.Keys.Select(name => Namespace + "." + name), StringComparer.Ordinal);
        foreach (var declaredClass in classes.Values.Where(d => !powers.ContainsKey(d.Name)).OrderBy(d => d.Name, StringComparer.Ordinal))
        {
            context.ReportDiagnostic(Diagnostic.Create(NoPower, declaredClass.Location, declaredClass.Name));
        }

        foreach (var power in export.Powers.Where(p => classes.ContainsKey(p.ClassName)))
        {
            var heroes = power.Items.Select(i => i.Hero).Distinct().ToList();
            if (heroes.Count > 1) context.ReportDiagnostic(Diagnostic.Create(SeveralHeroes, classes[power.ClassName].Location, power.Id, string.Join(", ", heroes)));

            var source = new StringBuilder()
                .Append("// <auto-generated> by FellowshipSim.Codex.Generators from the game data")
                .Append(export.BuildDate != null ? $" of {export.BuildDate}" : "").Append(". </auto-generated>\n")
                .Append("#nullable enable\n")
                .Append("namespace ").Append(Namespace).Append(";\n\n")
                .Append("partial class ").Append(power.ClassName).Append("\n{\n")
                .Append("    public const int PowerId = ").Append(power.Id).Append(";\n");
            if (power.Icon.Length > 0)
            {
                source.Append("\n    public const string PowerIcon = ").Append(Literal(power.Icon)).Append(";\n");
            }
            foreach (var item in power.Items)
            {
                source.Append("\n    public const int ").Append(PascalCase(item.Slot)).Append("ItemId = ").Append(item.Id).Append(";\n");
                if (item.Icon.Length > 0)
                {
                    source.Append("\n    public const string ").Append(PascalCase(item.Slot)).Append("ItemIcon = ").Append(Literal(item.Icon)).Append(";\n");
                }
            }
            var icon = power.Items.Where(i => i.Icon.Length > 0).Select(i => PascalCase(i.Slot) + "ItemIcon").FirstOrDefault()
                ?? (power.Icon.Length > 0 ? "PowerIcon" : null);
            var shared = new List<SharedTuningName>();
            var tunings = TuningNames.Of(power.Tunings, export.Segments, heroes, shared);
            var part = classes[power.ClassName];
            TuningNames.Report(context, part.Location, power.ClassName, $"legendary power {power.Id}", shared, part.Fields, tunings);
            if (tunings.Count > 0)
            {
                TuningNames.Write(source, tunings, false, true);
            }
            TuningNames.WriteTuned(context, source, DeclaredName, part.Location, power.ClassName, power.Id, part.Tuning, part.Tuning.Hides(classNames), [], tunings);
            source.Append("\n    public override int LegendaryPowerId => PowerId;\n")
                .Append("    public override string Name => ").Append(Literal(power.Name)).Append(";\n")
                .Append("    public override string HeroName => ").Append(Literal(heroes[0])).Append(";\n")
                .Append("    public override global::System.Collections.Generic.IReadOnlyList<int> ItemIds => [")
                .Append(string.Join(", ", power.Items.Select(i => $"{PascalCase(i.Slot)}ItemId"))).Append("];\n");
            if (icon != null) source.Append("    public override string? Icon => ").Append(icon).Append(";\n");
            source.Append("}\n");
            context.AddSource($"{power.ClassName}.g.cs", SourceText.From(source.ToString(), Encoding.UTF8));
        }

        var matched = new HashSet<string>(export.Powers.Where(p => classes.ContainsKey(p.ClassName)).Select(p => p.Id.ToString(CultureInfo.InvariantCulture)));
        context.AddSource("GameIcons.g.cs", SourceText.From(GameTables.Write("GameIcons",
        [
            new GameTable("LegendaryPowers", CSharpTypes.Int, CSharpTypes.String, false,
                new([.. export.PowerIcons.Where(p => !matched.Contains(p.Key))])),
            .. export.ItemTables,
        ], export.BuildDate), Encoding.UTF8));
        context.AddSource("GameHeroData.g.cs", SourceText.From(GameTables.Write("GameHeroData", export.HeroTables, export.BuildDate), Encoding.UTF8));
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
