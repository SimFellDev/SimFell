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
public sealed class DungeonGenerator : IIncrementalGenerator
{
    private const string Namespace = "FellowshipSim.Core.Domain";
    private const string ClassSuffix = "GameDungeon";
    private const string DungeonMarker = "\"$type\":\"dungeon\"";
    private const string CreatureMarker = "\"$type\":\"creature\"";
    private const string ArraySuffix = "[]";
    private const string PlacementsName = "DungeonPlacements";
    private const string FieldPrefix = "Dungeon";
    private const string FallbackClassName = "Dungeon";

    private static readonly DiagnosticDescriptor NoRecord = new(
        "CODEX034", "A partial dungeon class names no dungeon record",
        "The partial class {0}.{1} names no dungeon record in the game data; a dungeon class is in " + Namespace, "Codex", DiagnosticSeverity.Error, true);

    private static readonly DiagnosticDescriptor DeclaredName = new(
        "CODEX036", "A dungeon constant's name is a member of the class",
        "The class {0} or a base class has a member {1}, and {1} is a constant of dungeon {2}; rename the member", "Codex", DiagnosticSeverity.Error, true);

    private static readonly DiagnosticDescriptor NoCreature = new(
        "CODEX037", "A dungeon placement names no creature record",
        "Dungeon {0} places creatures {1}, which the game data has no creature record for; the class has no placement of them", "Codex", DiagnosticSeverity.Warning, true);

    private sealed record Constant(string Name, string Type, string Literal);

    private sealed record Placement(string CreatureClass, double PositionX, double PositionY, int? Patrol);

    private sealed record Record(int Id, string Name, string ClassName, EquatableArray<Constant> Fields, EquatableArray<TuningEntry> Tunings,
        EquatableArray<Placement> Placements, EquatableArray<int> UnknownCreatures);

    private sealed record Export(EquatableArray<Record> Records, EquatableArray<HeroSegment> Segments, string? BuildDate);

    private sealed record Declared(string Namespace, string Name, EquatableArray<string> Members, EquatableArray<string> Fields, Location? Location)
    {
        public bool Equals(Declared? other) => other != null && Namespace == other.Namespace && Name == other.Name && Members.Equals(other.Members)
            && Fields.Equals(other.Fields);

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
                    && declaration.Identifier.ValueText.EndsWith(ClassSuffix, StringComparison.Ordinal) && declaration.Identifier.ValueText != ClassSuffix,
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
        var members = new HashSet<string>(StringComparer.Ordinal) { type.Name };
        for (var t = type; t != null; t = t.BaseType)
        {
            foreach (var member in t.GetMembers()) members.Add(member.Name);
        }
        return new Declared(NamespaceOf(node)!, type.Name, new([.. members.OrderBy(m => m, StringComparer.Ordinal)]), new([.. TuningNames.FieldsOf(type)]),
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

        var dungeons = new List<DungeonDocument>();
        var creatures = new List<NamedCreature>();
        if (entities != null)
        {
            foreach (var line in entities.Lines)
            {
                ct.ThrowIfCancellationRequested();
                var text = line.ToString();
                var dungeon = text.Contains(DungeonMarker);
                if (!dungeon && !text.Contains(CreatureMarker)) continue;
                try
                {
                    switch (JsonSerializer.Deserialize<EntityDocument>(text, EntityDocuments.Options))
                    {
                        case DungeonDocument dungeonDocument:
                            dungeons.Add(dungeonDocument);
                            break;
                        case CreatureDocument creatureDocument:
                            creatures.Add(new NamedCreature(creatureDocument.Id, (creatureDocument.Name ?? "").Trim()));
                            break;
                    }
                }
                catch (JsonException)
                {
                }
            }
        }

        var creatureClass = CreatureClassNames.Of(creatures.OrderBy(c => c.Id));
        var shared = new HashSet<string>(dungeons.GroupBy(d => CreatureClassNames.PascalCase((d.Name ?? "").Trim())).Where(g => g.Count() > 1).Select(g => g.Key),
            StringComparer.Ordinal);
        var records = new List<Record>();
        foreach (var dungeonDocument in dungeons.OrderBy(d => d.Id))
        {
            var name = (dungeonDocument.Name ?? "").Trim();
            var className = CreatureClassNames.PascalCase(name);
            if (className.Length == 0 || shared.Contains(className) || !char.IsLetter(className[0])) className = $"{(className.Length == 0 ? FallbackClassName : className)}{dungeonDocument.Id}";
            var placements = new List<Placement>();
            var unknown = new SortedSet<int>();
            foreach (var placement in dungeonDocument.Placements ?? [])
            {
                if (placement.Creature == null || placement.Position == null) continue;
                if (creatureClass.TryGetValue(placement.Creature.Id, out var creatureClassName)) placements.Add(new Placement(creatureClassName, placement.Position.X, placement.Position.Y, placement.Patrol));
                else unknown.Add(placement.Creature.Id);
            }
            records.Add(new Record(dungeonDocument.Id, name, className + ClassSuffix, new([.. FieldsOf(dungeonDocument)]), new([.. TuningsOf(dungeonDocument)]), new([.. placements]),
                new([.. unknown])));
        }
        return new Export(new([.. records]), HeroSegments.Of(entities, ct), buildDate);
    }

    private static List<Constant> FieldsOf(DungeonDocument dungeon)
    {
        var fields = new List<Constant>();
        AddString(fields, "Description", dungeon.Description);
        AddTexture(fields, "Icon", dungeon.Icon);
        AddTexture(fields, "Background", dungeon.Background);
        AddNumber(fields, "MaxPlayers", dungeon.MaxPlayers);
        AddNumber(fields, "QualifierTime", dungeon.QualifierTime);
        AddNumber(fields, "RequiredScore", dungeon.RequiredScore);
        AddNumber(fields, "MinimumHeroRank", dungeon.MinimumHeroRank);
        AddString(fields, "LevelType", dungeon.LevelType);
        AddBool(fields, "SeasonalPinnacle", dungeon.SeasonalPinnacle);
        AddBool(fields, "AvailableForCasual", dungeon.AvailableForCasual);
        AddNumber(fields, "MinimumDifficulty", dungeon.MinimumDifficulty);
        AddBool(fields, "EnabledInGame", dungeon.EnabledInGame);
        if (dungeon.Difficulties is { Count: > 0 } difficulties)
        {
            fields.Add(new Constant("DungeonDifficulties", "int[]",
                "[" + string.Join(", ", difficulties.Select(v => v.ToString(CultureInfo.InvariantCulture))) + "]"));
        }
        return fields;
    }

    private static void AddString(List<Constant> fields, string name, string? value)
    {
        if (value is not { Length: > 0 } text) return;
        fields.Add(new Constant(FieldPrefix + name, CSharpTypes.String, Literal(text)));
    }

    private static void AddTexture(List<Constant> fields, string name, string? texture)
    {
        if (texture is not { Length: > 0 } textureText) return;
        fields.Add(new Constant(FieldPrefix + name, CSharpTypes.String, Literal(Textures.Url(textureText))));
    }

    private static void AddBool(List<Constant> fields, string name, bool? value)
    {
        if (value is not { } flag) return;
        fields.Add(new Constant(FieldPrefix + name, CSharpTypes.Bool, flag ? CSharpKeywords.True : CSharpKeywords.False));
    }

    private static void AddNumber(List<Constant> fields, string name, double? value)
    {
        if (value is not { } number) return;
        var whole = number == Math.Floor(number) && Math.Abs(number) <= int.MaxValue;
        fields.Add(new Constant(FieldPrefix + name, whole ? CSharpTypes.Int : CSharpTypes.Double,
            whole ? ((int)number).ToString(CultureInfo.InvariantCulture) : Number(number)));
    }

    private static List<TuningEntry> TuningsOf(DungeonDocument dungeon) =>
        TuningNames.Entries(dungeon.Tuning, ValueOf);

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
        var byClass = export.Records.ToDictionary(r => r.ClassName, StringComparer.Ordinal);
        var parts = new Dictionary<string, Declared>(StringComparer.Ordinal);
        foreach (var declaredClass in declared.GroupBy(d => new ClassKey(d.Namespace, d.Name)).Select(g => g.First()))
        {
            if (declaredClass.Namespace == Namespace && byClass.ContainsKey(declaredClass.Name))
            {
                parts[declaredClass.Name] = declaredClass;
                continue;
            }
            context.ReportDiagnostic(Diagnostic.Create(NoRecord, declaredClass.Location, declaredClass.Namespace, declaredClass.Name));
        }

        foreach (var record in export.Records)
        {
            parts.TryGetValue(record.ClassName, out var part);
            var location = part?.Location ?? Location.None;
            var members = new HashSet<string>(part?.Members ?? new EquatableArray<string>([]), StringComparer.Ordinal);
            if (record.UnknownCreatures.Any())
            {
                context.ReportDiagnostic(Diagnostic.Create(NoCreature, location, record.Id, string.Join(", ", record.UnknownCreatures)));
            }

            var constants = new List<Constant>
            {
                new("DungeonId", CSharpTypes.Int, record.Id.ToString(CultureInfo.InvariantCulture)),
                new("DungeonName", CSharpTypes.String, Literal(record.Name)),
            };
            constants.AddRange(record.Fields);
            var shared = new List<SharedTuningName>();
            var tunings = TuningNames.Of(record.Tunings, export.Segments, [], shared);
            TuningNames.Report(context, location, record.ClassName, $"dungeon {record.Id}", shared, part?.Fields ?? new EquatableArray<string>([]), tunings);

            var source = new StringBuilder()
                .Append("// <auto-generated> by FellowshipSim.Codex.Generators from the game data")
                .Append(export.BuildDate != null ? $" of {export.BuildDate}" : "").Append(". </auto-generated>\n")
                .Append("#nullable enable\n")
                .Append("namespace ").Append(Namespace).Append(";\n\n")
                .Append("public partial class ").Append(record.ClassName).Append(" : GameDungeon\n{\n");
            foreach (var constant in constants)
            {
                if (members.Contains(constant.Name))
                {
                    context.ReportDiagnostic(Diagnostic.Create(DeclaredName, location, record.ClassName, constant.Name, record.Id));
                    continue;
                }
                source.Append(constant.Type.EndsWith(ArraySuffix, StringComparison.Ordinal) ? "    public static readonly " : "    public const ")
                    .Append(constant.Type).Append(' ').Append(constant.Name).Append(" = ").Append(constant.Literal).Append(";\n\n");
            }
            if (members.Contains(PlacementsName))
            {
                context.ReportDiagnostic(Diagnostic.Create(DeclaredName, location, record.ClassName, PlacementsName, record.Id));
            }
            else
            {
                source.Append("    public static readonly CodexPlacement[] DungeonPlacements =\n    [\n");
                foreach (var placement in record.Placements)
                {
                    source.Append("        new(").Append(placement.CreatureClass).Append(".ID, () => new ").Append(placement.CreatureClass).Append("(), ").Append(Number(placement.PositionX)).Append(", ").Append(Number(placement.PositionY))
                        .Append(", ").Append(placement.Patrol?.ToString(CultureInfo.InvariantCulture) ?? "null").Append("),\n");
                }
                source.Append("    ];\n\n");
            }
            if (tunings.Count > 0)
            {
                if (members.Contains(TuningNames.ConstantsName))
                {
                    context.ReportDiagnostic(Diagnostic.Create(DeclaredName, location, record.ClassName, TuningNames.ConstantsName, record.Id));
                }
                else
                {
                    TuningNames.Write(source, tunings, false, false);
                    source.Append('\n');
                }
            }
            source.Append("    public override int Id => DungeonId;\n\n")
                .Append("    public override string Name => DungeonName;\n\n")
                .Append("    public override IReadOnlyList<CodexPlacement> Placements => DungeonPlacements;\n")
                .Append("}\n");
            context.AddSource($"Dungeons.{record.ClassName}.g.cs", SourceText.From(source.ToString(), Encoding.UTF8));
        }
        WriteList(context, export);
    }

    private static void WriteList(SourceProductionContext context, Export export)
    {
        var source = new StringBuilder()
            .Append("// <auto-generated> by FellowshipSim.Codex.Generators from the game data. </auto-generated>\n")
            .Append("#nullable enable\n")
            .Append("namespace ").Append(Namespace).Append(";\n\n")
            .Append("partial class GameDungeon\n{\n")
            .Append("    public static IReadOnlyList<GameDungeon> All { get; } =\n    [\n");
        foreach (var record in export.Records)
        {
            source.Append("        new ").Append(record.ClassName).Append("(),\n");
        }
        source.Append("    ];\n\n")
            .Append("    private static readonly Dictionary<int, GameDungeon> _byId = All.ToDictionary(d => d.Id);\n\n")
            .Append("    public static GameDungeon? ById(int id) => _byId.GetValueOrDefault(id);\n")
            .Append("}\n");
        context.AddSource("GameDungeon.g.cs", SourceText.From(source.ToString(), Encoding.UTF8));
    }

    private static string Literal(string value) => SymbolDisplay.FormatLiteral(value, true);

    private static string Number(double value) => value.ToString("R", CultureInfo.InvariantCulture);
}
