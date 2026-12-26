using System.Collections.Immutable;
using System.Globalization;
using System.Text;
using System.Text.Json;
using Fellowship.SDK;
using Fellowship.SDK.Documents;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace FellowshipSim.Codex.Generators;

[Generator(LanguageNames.CSharp)]
public sealed class GlyphGenerator : IIncrementalGenerator
{
    private const string GlyphType = "FellowshipSim.Core.Customization.Glyphs.Glyph";
    private const string GlyphNamespace = "FellowshipSim.Core.Customization.Glyphs";
    private const string GlyphMarker = "\"$type\":\"glyph\"";
    private const string GlyphIconName = "GlyphIcon";

    private static readonly DiagnosticDescriptor NoRecord = new(
        "CODEX018", "A partial glyph class names no glyph record",
        "The partial class {0} names no glyph record in the game data", "Codex", DiagnosticSeverity.Error, true);

    private static readonly DiagnosticDescriptor SeveralRecords = new(
        "CODEX019", "A partial glyph class names several glyph records",
        "The partial class {0} names the glyph records {1} in the game data", "Codex", DiagnosticSeverity.Error, true);

    private static readonly DiagnosticDescriptor DeclaredName = new(
        "CODEX021", "A glyph constant's name is a member of the class",
        "The class {0} or a base class has a member {1}, and {1} is a member of glyph {2}; rename the class's member", "Codex", DiagnosticSeverity.Error, true);

    private sealed record Member(string Name, string Type, string Literal);

    private readonly record struct GlyphIconEntry(int Id, string? Icon);

    private sealed record Record(int Id, string Name, string ClassName, EquatableArray<Member> Fields, EquatableArray<TuningEntry> Tunings);

    private sealed record Export(EquatableArray<Record> Records, EquatableArray<HeroSegment> Segments, string? BuildDate);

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
                    && NamespaceOf(declaration) is { } namespaceName && namespaceName.StartsWith(GlyphNamespace, StringComparison.Ordinal),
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
        var glyph = false;
        var members = new HashSet<string>(StringComparer.Ordinal) { type.Name };
        for (var t = type; t != null; t = t.BaseType)
        {
            if (!SymbolEqualityComparer.Default.Equals(t, type) && t.ToDisplayString() == GlyphType) glyph = true;
            foreach (var member in t.GetMembers()) members.Add(member.Name);
        }
        if (!glyph) return null;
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

        var records = new List<Record>();
        if (entities != null)
        {
            foreach (var line in entities.Lines)
            {
                ct.ThrowIfCancellationRequested();
                var text = line.ToString();
                if (!text.Contains(GlyphMarker)) continue;
                GlyphDocument? document;
                try
                {
                    document = JsonSerializer.Deserialize<EntityDocument>(text, EntityDocuments.Options) as GlyphDocument;
                }
                catch (JsonException)
                {
                    continue;
                }
                var name = (document?.Name ?? "").Trim();
                if (document == null || name.Length == 0) continue;
                records.Add(new Record(document.Id, name, PascalCase(name), new([.. FieldsOf(document)]), new([.. TuningsOf(document)])));
            }
        }
        return new Export(new([.. records.OrderBy(r => r.Id)]), HeroSegments.Of(entities, ct), buildDate);
    }

    private static List<Member> FieldsOf(GlyphDocument glyph)
    {
        var fields = new List<Member>();
        if (glyph.Icon is { Length: > 0 } icon)
        {
            fields.Add(new Member(GlyphIconName, CSharpTypes.String, Literal(Textures.Url(icon))));
        }
        if (glyph.MaxRank is { } maxRank)
        {
            fields.Add(new Member("GlyphMaxRank", CSharpTypes.Int, maxRank.ToString(CultureInfo.InvariantCulture)));
        }
        if (glyph.AbilityRank is { } abilityRank)
        {
            fields.Add(new Member("GlyphAbilityRank", CSharpTypes.Int, abilityRank.ToString(CultureInfo.InvariantCulture)));
        }
        return fields;
    }

    private static List<TuningEntry> TuningsOf(GlyphDocument glyph) => TuningNames.Entries(glyph.Tuning, ValueOf);

    private static TuningLiteral? ValueOf(object? value)
    {
        if (value is not JsonElement element) return null;
        if (element.ValueKind != JsonValueKind.Array) return ScalarOf(element);
        var ranks = element.EnumerateArray().ToList();
        if (ranks.Count == 0 || ranks.Any(r => r.ValueKind != JsonValueKind.Number)) return null;
        var numbers = ranks.Select(r => r.GetDouble()).ToList();
        if (numbers.Distinct().Count() > 1) return new TuningLiteral("double[]", string.Join(", ", numbers.Select(Number)), true);
        var whole = ranks.All(r => r.TryGetInt32(out _) && r.GetRawText().IndexOfAny(['.', 'e', 'E']) < 0);
        return whole ? new TuningLiteral(CSharpTypes.Int, ((int)numbers[0]).ToString(CultureInfo.InvariantCulture), false) : new TuningLiteral(CSharpTypes.Double, Number(numbers[0]), false);
    }

    private static TuningLiteral? ScalarOf(JsonElement element)
    {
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
            var all = new List<Member>
            {
                new("GlyphId", CSharpTypes.Int, record.Id.ToString(CultureInfo.InvariantCulture)),
                new("GlyphName", CSharpTypes.String, Literal(record.Name)),
            };
            all.AddRange(record.Fields);
            var shared = new List<SharedTuningName>();
            var tunings = TuningNames.Of(record.Tunings, export.Segments, [], shared);
            TuningNames.Report(context, declaredClass.Location, declaredClass.Name, $"glyph {record.Id}", shared, declaredClass.Fields, tunings);

            var source = new StringBuilder()
                .Append("// <auto-generated> by FellowshipSim.Codex.Generators from the game data")
                .Append(export.BuildDate != null ? $" of {export.BuildDate}" : "").Append(". </auto-generated>\n")
                .Append("#nullable enable\n")
                .Append("namespace ").Append(declaredClass.Namespace).Append(";\n\n")
                .Append("partial class ").Append(declaredClass.Name).Append("\n{\n");
            var first = true;
            var written = new HashSet<string>(StringComparer.Ordinal);
            foreach (var member in all)
            {
                if (members.Contains(member.Name))
                {
                    context.ReportDiagnostic(Diagnostic.Create(DeclaredName, declaredClass.Location, declaredClass.Name, member.Name, record.Id));
                    continue;
                }
                if (!first) source.Append('\n');
                first = false;
                written.Add(member.Name);
                source.Append("    public const ").Append(member.Type).Append(' ').Append(member.Name).Append(" = ").Append(member.Literal).Append(";\n");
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
            if (written.Contains(GlyphIconName))
            {
                source.Append("\n    public override string? Icon => GlyphIcon;\n");
            }
            source.Append("}\n");
            context.AddSource($"Glyphs.{declaredClass.Name}.g.cs", SourceText.From(source.ToString(), Encoding.UTF8));
        }

        var unmatched = export.Records.Where(r => !matched.Contains(r.Id)).OrderBy(r => r.Id)
            .Select(r => new GlyphIconEntry(r.Id, r.Fields.FirstOrDefault(f => f.Name == GlyphIconName)?.Literal))
            .Where(r => r.Icon != null)
            .Select(r => new TableEntry(r.Id.ToString(CultureInfo.InvariantCulture), r.Icon!));
        context.AddSource("GameIcons.g.cs", SourceText.From(GameTables.Write("GameIcons",
        [
            new GameTable("Glyphs", CSharpTypes.Int, CSharpTypes.String, false, new([.. unmatched])),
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
