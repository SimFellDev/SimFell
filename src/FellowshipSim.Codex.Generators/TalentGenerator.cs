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
public sealed class TalentGenerator : IIncrementalGenerator
{
    private const string HeroesNamespace = "FellowshipSim.Core.Heroes.";
    private const string TalentType = "FellowshipSim.Core.Domain.Talent";
    private const string TalentMarker = "\"$type\":\"talent\"";
    private const string TalentIconName = "TalentIcon";

    private static readonly DiagnosticDescriptor NoTalent = new(
        "CODEX010", "A partial talent class names no talent record",
        "The partial class {0} names no talent record of hero {1} in the game data", "Codex", DiagnosticSeverity.Error, true);

    private static readonly DiagnosticDescriptor SeveralTalents = new(
        "CODEX011", "A partial talent class names several talent records",
        "The partial class {0} names the talent records {1} of hero {2} in the game data", "Codex", DiagnosticSeverity.Error, true);

    private static readonly DiagnosticDescriptor DeclaredName = new(
        "CODEX013", "A talent constant's name is a member of the class",
        "The class {0} or a base class has a member {1}, and {1} is a constant of talent {2}; rename the member", "Codex", DiagnosticSeverity.Error, true);

    private sealed record Constant(string Name, string Type, string Literal, string? Field = null);

    private sealed record Record(int Id, string Name, string ClassName, EquatableArray<string> Heroes,
        EquatableArray<Constant> Fields, EquatableArray<TuningEntry> Tunings);

    private sealed record Listed(int Id, string Name, string Icon, bool InSlot);

    private sealed record Export(EquatableArray<Record> Records, EquatableArray<Listed> All, EquatableArray<HeroSegment> Segments, string? BuildDate);

    private sealed record Declared(string Namespace, string Name, string Hero, EquatableArray<string> Members, EquatableArray<string> Fields, DeclaredTuning Tuning, Location? Location)
    {
        public bool Equals(Declared? other) => other != null && Namespace == other.Namespace && Name == other.Name && Hero == other.Hero
            && Members.Equals(other.Members) && Fields.Equals(other.Fields) && Tuning.Equals(other.Tuning);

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
                    && NamespaceOf(declaration) is { } namespaceName && namespaceName.StartsWith(HeroesNamespace, StringComparison.Ordinal),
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
        var talent = false;
        var members = new HashSet<string>(StringComparer.Ordinal) { type.Name };
        for (var t = type; t != null; t = t.BaseType)
        {
            if (t.ToDisplayString() == TalentType) talent = true;
            foreach (var member in t.GetMembers()) members.Add(member.Name);
        }
        if (!talent) return null;
        var namespaceName = NamespaceOf(node)!;
        var hero = namespaceName.Substring(HeroesNamespace.Length).Split('.')[0];
        return new Declared(namespaceName, type.Name, hero, new([.. members.OrderBy(m => m, StringComparer.Ordinal)]), new([.. TuningNames.FieldsOf(type)]), DeclaredTuning.Of(type),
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

        var talents = new List<TalentDocument>();
        var slotHeroes = new Dictionary<int, List<string>>();
        if (entities != null)
        {
            foreach (var line in entities.Lines)
            {
                ct.ThrowIfCancellationRequested();
                var text = line.ToString();
                if (!text.Contains(TalentMarker) && !text.Contains(TalentSlotMarker)) continue;
                try
                {
                    switch (JsonSerializer.Deserialize<EntityDocument>(text, EntityDocuments.Options))
                    {
                        case TalentDocument talentDocument:
                            talents.Add(talentDocument);
                            break;
                        case TalentSlotDocument { Talent: { } slotted } slot:
                            if (!slotHeroes.TryGetValue(slotted.Id, out var heroes)) slotHeroes[slotted.Id] = heroes = [];
                            heroes.Add(slot.Hero.ToString());
                            break;
                    }
                }
                catch (JsonException)
                {
                }
            }
        }

        var records = new List<Record>();
        foreach (var talent in talents.OrderBy(t => t.Id))
        {
            var name = (talent.Name ?? "").Trim();
            var heroes = (slotHeroes.TryGetValue(talent.Id, out var slotted) ? slotted : [])
                .Concat((talent.Origins ?? []).Where(o => o.Type == EntityType.Hero).Select(o => (o.Name ?? "").Trim()))
                .Where(h => h.Length > 0).Distinct().ToList();
            if (name.Length == 0 || heroes.Count == 0) continue;
            var fields = FieldsOf(talent);
            var keys = FieldTuning.KeysOf(talent, fields.Select(f => f.Field).OfType<string>(), talent);
            var merged = new HashSet<string>(keys.Values.SelectMany(k => k), StringComparer.Ordinal);
            records.Add(new Record(talent.Id, name, PascalCase(name), new([.. heroes]),
                new([.. fields]),
                new([.. TuningsOf(talent).Where(t => !merged.Contains(t.Key))])));
        }
        var all = talents.OrderBy(t => t.Id)
            .Select(t => new Listed(t.Id, t.Name ?? "", t.Icon is { Length: > 0 } icon ? Textures.Url(icon) : "", slotHeroes.ContainsKey(t.Id)))
            .ToList();
        return new Export(new([.. records]), new([.. all]), HeroSegments.Of(entities, ct), buildDate);
    }

    private static List<Constant> FieldsOf(TalentDocument talent)
    {
        var fields = new List<Constant>();
        if (talent.Icon is { Length: > 0 } icon)
        {
            fields.Add(new Constant(TalentIconName, CSharpTypes.String, Literal(Textures.Url(icon))));
        }
        AddNumber(fields, "Cooldown", "cooldown", talent.Cooldown);
        AddNumber(fields, "Cost", "cost", talent.Cost);
        AddNumber(fields, "Duration", "duration", talent.Duration);
        AddNumber(fields, "Range", "range", talent.Range);
        AddNumber(fields, "Radius", "radius", talent.Radius);
        return fields;
    }

    private static void AddNumber(List<Constant> fields, string name, string field, double? value)
    {
        if (value is not { } number) return;
        var whole = number == Math.Floor(number) && Math.Abs(number) <= int.MaxValue;
        fields.Add(new Constant("Talent" + name, whole ? CSharpTypes.Int : CSharpTypes.Double,
            whole ? ((int)number).ToString(CultureInfo.InvariantCulture) : Number(number), field));
    }

    private static List<TuningEntry> TuningsOf(TalentDocument talent) =>
        TuningNames.Entries(talent.Tuning, ValueOf);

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
        var byClass = export.Records.ToLookup(r => r.ClassName);
        var matched = new HashSet<int>();
        var classes = declared.GroupBy(d => new ClassKey(d.Namespace, d.Name)).Select(g => g.First()).Where(d => !d.Tuning.IsHandWritten).ToList();
        var classNames = new HashSet<string>(classes.Select(d => d.Namespace + "." + d.Name), StringComparer.Ordinal);
        foreach (var declaredClass in classes
                     .OrderBy(d => d.Namespace, StringComparer.Ordinal).ThenBy(d => d.Name, StringComparer.Ordinal))
        {
            var candidates = byClass[declaredClass.Name].Where(r => r.Heroes.Contains(declaredClass.Hero)).ToList();
            if (candidates.Count == 0)
            {
                context.ReportDiagnostic(Diagnostic.Create(NoTalent, declaredClass.Location, declaredClass.Name, declaredClass.Hero));
                continue;
            }
            if (candidates.Count != 1)
            {
                context.ReportDiagnostic(Diagnostic.Create(SeveralTalents, declaredClass.Location, declaredClass.Name, string.Join(", ", candidates.Select(r => r.Id)), declaredClass.Hero));
                continue;
            }

            var record = candidates[0];
            matched.Add(record.Id);
            var members = new HashSet<string>(declaredClass.Members, StringComparer.Ordinal);
            var constants = new List<Constant>
            {
                new("TalentId", CSharpTypes.Int, record.Id.ToString(CultureInfo.InvariantCulture)),
                new("TalentName", CSharpTypes.String, Literal(record.Name)),
            };
            constants.AddRange(record.Fields);
            var shared = new List<SharedTuningName>();
            var tunings = TuningNames.Of(record.Tunings, export.Segments, [declaredClass.Hero], shared);
            TuningNames.Report(context, declaredClass.Location, declaredClass.Name, $"talent {record.Id}", shared, declaredClass.Fields, tunings);

            var source = new StringBuilder()
                .Append("// <auto-generated> by FellowshipSim.Codex.Generators from the game data")
                .Append(export.BuildDate != null ? $" of {export.BuildDate}" : "").Append(". </auto-generated>\n")
                .Append("#nullable enable\n")
                .Append("namespace ").Append(declaredClass.Namespace).Append(";\n\n")
                .Append("partial class ").Append(declaredClass.Name).Append("\n{\n");
            var first = true;
            var written = new HashSet<string>(StringComparer.Ordinal);
            foreach (var constant in constants)
            {
                if (members.Contains(constant.Name))
                {
                    context.ReportDiagnostic(Diagnostic.Create(DeclaredName, declaredClass.Location, declaredClass.Name, constant.Name, record.Id));
                    continue;
                }
                if (!first) source.Append('\n');
                first = false;
                written.Add(constant.Name);
                source.Append("    public const ").Append(constant.Type).Append(' ').Append(constant.Name).Append(" = ").Append(constant.Literal).Append(";\n");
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
                constants.Where(c => !members.Contains(c.Name)).Select(c => new TuningField(c.Name, c.Type)),
                members.Contains(TuningNames.ConstantsName) ? [] : tunings);
            if (written.Contains(TalentIconName))
            {
                source.Append("\n    public override string? Icon => TalentIcon;\n");
            }
            source.Append("}\n");
            context.AddSource($"{declaredClass.Namespace.Substring(HeroesNamespace.Length)}.{declaredClass.Name}.g.cs", SourceText.From(source.ToString(), Encoding.UTF8));
        }

        var unmatched = export.All.Where(t => !matched.Contains(t.Id)).ToList();
        string Key(Listed listed) => listed.Id.ToString(CultureInfo.InvariantCulture);
        context.AddSource("GameIcons.g.cs", SourceText.From(GameTables.Write("GameIcons",
        [
            new GameTable("Talents", CSharpTypes.Int, CSharpTypes.String, false,
                new([.. unmatched.Where(t => t.Icon.Length > 0).Select(t => new TableEntry(Key(t), Literal(t.Icon)))])),
        ], export.BuildDate), Encoding.UTF8));
        context.AddSource("GameHeroData.g.cs", SourceText.From(GameTables.Write("GameHeroData",
        [
            new GameTable("TalentNames", CSharpTypes.Int, CSharpTypes.String, false,
                new([.. unmatched.Where(t => t.InSlot).Select(t => new TableEntry(Key(t), Literal(t.Name)))])),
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
