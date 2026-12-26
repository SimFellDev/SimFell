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
public sealed class AugmentationGenerator : IIncrementalGenerator
{
    private const string CustomizationNamespace = "FellowshipSim.Core.Customization.";
    private const string AugmentationType = "FellowshipSim.Core.Customization.Augmentations.Augmentation";
    private const string AspectMarker = "\"$type\":\"aspect\"";
    private const string SigilMarker = "\"$type\":\"sigil\"";
    private const string ProtectiveEnchantMarker = "\"$type\":\"protective-enchant\"";
    private const string TraitKeyPrefix = "Trait";
    private const string IconSuffix = "Icon";
    private const int TraitPrefixSegmentCount = 2;

    private static readonly AugmentationKind[] Kinds =
    [
        new("FellowshipSim.Core.Customization.Aspects.Aspect", "Aspect"),
        new("FellowshipSim.Core.Customization.Sigils.Sigil", "Sigil"),
        new("FellowshipSim.Core.Customization.ProtectiveEnchants.ProtectiveEnchant", "ProtectiveEnchant"),
    ];

    private readonly record struct AugmentationKind(string Base, string Type);

    private readonly record struct AugmentationIcon(int Id, string? Icon);

    private static readonly DiagnosticDescriptor NoRecord = new(
        "CODEX014", "A partial augmentation class names no augmentation record",
        "The partial class {0} names no {1} record in the game data", "Codex", DiagnosticSeverity.Error, true);

    private static readonly DiagnosticDescriptor SeveralRecords = new(
        "CODEX015", "A partial augmentation class names several augmentation records",
        "The partial class {0} names the {1} records {2} in the game data", "Codex", DiagnosticSeverity.Error, true);

    private static readonly DiagnosticDescriptor DeclaredName = new(
        "CODEX017", "An augmentation constant's name is a member of the class",
        "The class {0} or a base class has a member {1}, and {1} is a member of {2}; rename the class's member", "Codex", DiagnosticSeverity.Error, true);

    private static readonly DiagnosticDescriptor NoTriggerAbility = new(
        "CODEX059", "A protective enchant's hero description names no ability of the hero",
        "The protective enchant {0}'s description for {1} names {2}, and {1} has no ability record of that name", "Codex", DiagnosticSeverity.Warning, true);

    private const string HeroLineStart = "{\"$type\":\"hero\"";
    private const string DescriptionsByHeroProperty = "descriptionsByHero";
    private const string HeroesProperty = "heroes";
    private const string IdProperty = "id";
    private const string NameProperty = "name";
    private const string CategoryProperty = "category";
    private const string TriggerTagStart = "<rt.absorb>";
    private const string TagEnd = "</>";
    private const string TriggerMethod = "TriggerAbilityIdOf";
    private const string ProtectiveEnchantType = "ProtectiveEnchant";

    private sealed record Member(string Name, string Type, string Literal, string? Field = null);

    private sealed record HeroTrigger(int HeroId, string Hero, int AbilityId, string Ability);

    private sealed record UnresolvedTrigger(string Hero, string Ability);

    private sealed record HeroAbility(int Id, string Name, string Hero, bool Castable);

    private sealed record DescribedTrigger(string Hero, string Ability);

    private sealed record Record(string Type, int Id, string Name, string ClassName,
        EquatableArray<Member> Fields, EquatableArray<TuningEntry> Tunings,
        EquatableArray<HeroTrigger> Triggers = default, EquatableArray<UnresolvedTrigger> Unresolved = default);

    private sealed record Export(EquatableArray<Record> Records, EquatableArray<HeroSegment> Segments, string? BuildDate);

    private sealed record Declared(string Namespace, string Name, string Type, EquatableArray<string> Members, EquatableArray<string> Fields, DeclaredTuning Tuning, Location? Location)
    {
        public bool Equals(Declared? other) => other != null && Namespace == other.Namespace && Name == other.Name && Type == other.Type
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
                    && NamespaceOf(declaration) is { } namespaceName && namespaceName.StartsWith(CustomizationNamespace, StringComparison.Ordinal),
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
        var augmentation = false;
        var kind = "";
        var members = new HashSet<string>(StringComparer.Ordinal) { type.Name };
        for (var t = type; t != null; t = t.BaseType)
        {
            var name = t.ToDisplayString();
            if (name == AugmentationType) augmentation = true;
            foreach (var (baseName, recordType) in Kinds)
            {
                if (name == baseName && kind.Length == 0) kind = recordType;
            }
            foreach (var member in t.GetMembers()) members.Add(member.Name);
        }
        if (!augmentation) return null;
        return new Declared(NamespaceOf(node)!, type.Name, kind, new([.. members.OrderBy(m => m, StringComparer.Ordinal)]), new([.. TuningNames.FieldsOf(type)]), DeclaredTuning.Of(type),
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
        var described = new Dictionary<int, List<DescribedTrigger>>();
        var heroIds = new Dictionary<string, int>(StringComparer.Ordinal);
        var heroAbilities = new List<HeroAbility>();
        if (entities != null)
        {
            foreach (var line in entities.Lines)
            {
                ct.ThrowIfCancellationRequested();
                var text = line.ToString();
                if (text.StartsWith(HeroLineStart, StringComparison.Ordinal))
                {
                    if (HeroOf(text) is { } hero) heroIds[hero.Name] = hero.Id;
                    continue;
                }
                if (text.StartsWith(ExportMarkers.AbilityLineStart, StringComparison.Ordinal))
                {
                    heroAbilities.AddRange(HeroAbilitiesOf(text));
                    continue;
                }
                if (!text.Contains(AspectMarker) && !text.Contains(SigilMarker) && !text.Contains(ProtectiveEnchantMarker)) continue;
                AugmentationDocument? document;
                try
                {
                    document = JsonSerializer.Deserialize<EntityDocument>(text, EntityDocuments.Options) as AugmentationDocument;
                }
                catch (JsonException)
                {
                    continue;
                }
                var type = document switch
                {
                    AspectDocument => "Aspect",
                    SigilDocument => "Sigil",
                    ProtectiveEnchantDocument => "ProtectiveEnchant",
                    _ => null,
                };
                var name = (document?.Name ?? "").Trim();
                if (document == null || type == null || name.Length == 0) continue;
                var fields = FieldsOf(document, type);
                var keys = FieldTuning.KeysOf(document, fields.Select(f => f.Field).OfType<string>(), document);
                var merged = new HashSet<string>(keys.Values.SelectMany(k => k), StringComparer.Ordinal);
                if (document is ProtectiveEnchantDocument) described[document.Id] = DescribedTriggersOf(text);
                records.Add(new Record(type, document.Id, name, PascalCase(name),
                    new([.. fields]),
                    new([.. TuningsOf(document).Where(t => !merged.Contains(t.Key)), .. RanksOf(document)])));
            }
        }
        var resolved = records.Select(r => described.TryGetValue(r.Id, out var triggers) && r.Type == ProtectiveEnchantType
            ? Resolve(r, triggers, heroIds, heroAbilities)
            : r);
        return new Export(new([.. resolved.OrderBy(r => r.Type, StringComparer.Ordinal).ThenBy(r => r.Id)]), HeroSegments.Of(entities, ct), buildDate);
    }

    private readonly record struct NamedHero(int Id, string Name);

    private static NamedHero? HeroOf(string text)
    {
        try
        {
            using var document = JsonDocument.Parse(text);
            var root = document.RootElement;
            return root.TryGetProperty(IdProperty, out var id) && id.ValueKind == JsonValueKind.Number
                && root.TryGetProperty(NameProperty, out var name) && name.GetString() is { Length: > 0 } heroName
                ? new NamedHero(id.GetInt32(), heroName)
                : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static List<HeroAbility> HeroAbilitiesOf(string text)
    {
        var abilities = new List<HeroAbility>();
        if (!text.Contains("\"" + HeroesProperty + "\":[")) return abilities;
        try
        {
            using var document = JsonDocument.Parse(text);
            var root = document.RootElement;
            if (!root.TryGetProperty(IdProperty, out var id) || id.ValueKind != JsonValueKind.Number
                || !root.TryGetProperty(NameProperty, out var name) || name.GetString() is not { Length: > 0 } abilityName
                || !root.TryGetProperty(HeroesProperty, out var heroes) || heroes.ValueKind != JsonValueKind.Array) return abilities;
            var castable = root.TryGetProperty(CategoryProperty, out _);
            foreach (var hero in heroes.EnumerateArray())
            {
                if (hero.GetString() is { Length: > 0 } heroName) abilities.Add(new HeroAbility(id.GetInt32(), abilityName.Trim(), heroName, castable));
            }
        }
        catch (JsonException)
        {
        }
        return abilities;
    }

    private static List<DescribedTrigger> DescribedTriggersOf(string text)
    {
        var triggers = new List<DescribedTrigger>();
        try
        {
            using var document = JsonDocument.Parse(text);
            if (!document.RootElement.TryGetProperty(DescriptionsByHeroProperty, out var byHero) || byHero.ValueKind != JsonValueKind.Object) return triggers;
            foreach (var hero in byHero.EnumerateObject())
            {
                var description = hero.Value.GetString() ?? "";
                var start = description.IndexOf(TriggerTagStart, StringComparison.Ordinal);
                if (start < 0) continue;
                start += TriggerTagStart.Length;
                var end = description.IndexOf(TagEnd, start, StringComparison.Ordinal);
                if (end <= start) continue;
                triggers.Add(new DescribedTrigger(hero.Name, description.Substring(start, end - start).Trim()));
            }
        }
        catch (JsonException)
        {
        }
        return triggers;
    }

    private static Record Resolve(Record record, List<DescribedTrigger> triggers, Dictionary<string, int> heroIds, List<HeroAbility> heroAbilities)
    {
        var resolved = new List<HeroTrigger>();
        var unresolved = new List<UnresolvedTrigger>();
        foreach (var trigger in triggers.OrderBy(t => t.Hero, StringComparer.Ordinal))
        {
            var ability = heroAbilities
                .Where(a => a.Hero == trigger.Hero && a.Name == trigger.Ability)
                .OrderByDescending(a => a.Castable).ThenBy(a => a.Id)
                .FirstOrDefault();
            if (ability == null || !heroIds.TryGetValue(trigger.Hero, out var heroId))
            {
                unresolved.Add(new UnresolvedTrigger(trigger.Hero, trigger.Ability));
                continue;
            }
            resolved.Add(new HeroTrigger(heroId, trigger.Hero, ability.Id, ability.Name));
        }
        return record with { Triggers = new([.. resolved.OrderBy(t => t.HeroId)]), Unresolved = new([.. unresolved]) };
    }

    private static string Words(string pascal)
    {
        var result = new StringBuilder();
        foreach (var character in pascal)
        {
            if (char.IsUpper(character) && result.Length > 0) result.Append(' ');
            result.Append(char.ToLowerInvariant(character));
        }
        return result.ToString();
    }

    private static List<Member> FieldsOf(AugmentationDocument augmentation, string type)
    {
        var fields = new List<Member>();
        if (augmentation.Icon is { Length: > 0 } icon)
        {
            fields.Add(new Member(type + IconSuffix, CSharpTypes.String, Literal(Textures.Url(icon))));
        }
        AddNumber(fields, type + "MaxRank", augmentation.MaxRank, "maxRank");
        AddNumber(fields, type + "RandomChance", augmentation.RandomChance, "randomChance");
        AddNumber(fields, type + "Cooldown", augmentation.Cooldown, "cooldown");
        AddNumber(fields, type + "Duration", augmentation.Duration, "duration");
        if (augmentation.ProcRolls is [{ ProcsPerMinute: { } ppm } roll] && !(augmentation.RankRuns ?? []).Any(r => r.Key == roll.Row))
        {
            AddNumber(fields, type + "ProcsPerMinute", ppm);
        }
        return fields;
    }

    private static void AddNumber(List<Member> fields, string name, double? value, string? field = null)
    {
        if (value is not { } number) return;
        var whole = number == Math.Floor(number) && Math.Abs(number) <= int.MaxValue;
        fields.Add(new Member(name, whole ? CSharpTypes.Int : CSharpTypes.Double, whole ? ((int)number).ToString(CultureInfo.InvariantCulture) : Number(number), field));
    }

    private static List<TuningEntry> TuningsOf(AugmentationDocument augmentation) =>
        TuningNames.Entries(augmentation.Tuning, ValueOf);

    private static List<TuningEntry> RanksOf(AugmentationDocument augmentation)
    {
        var ranks = new List<TuningEntry>();
        foreach (var run in (augmentation.RankRuns ?? []).Where(r => r.Key is { Length: > 0 }))
        {
            if (run.Values is not { Count: > 0 } values || values.Any(x => x == null)) continue;
            var segments = run.Key!.Split('.');
            var nameKey = string.Join(".", segments.Skip(segments.Length > TraitPrefixSegmentCount && segments[0] == TraitKeyPrefix ? TraitPrefixSegmentCount : 0));
            ranks.Add(new TuningEntry(run.Key!, nameKey, "double[]", string.Join(", ", values.Select(x => Number(x!.Value))), true));
        }
        return ranks;
    }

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
            var candidates = byClass[declaredClass.Name].Where(r => declaredClass.Type.Length == 0 || r.Type == declaredClass.Type).ToList();
            var kind = declaredClass.Type.Length > 0 ? Words(declaredClass.Type) : "aspect, sigil or protective enchant";
            if (candidates.Count == 0)
            {
                context.ReportDiagnostic(Diagnostic.Create(NoRecord, declaredClass.Location, declaredClass.Name, kind));
                continue;
            }
            if (candidates.Count != 1)
            {
                context.ReportDiagnostic(Diagnostic.Create(SeveralRecords, declaredClass.Location, declaredClass.Name, kind,
                    string.Join(", ", candidates.Select(r => $"{Words(r.Type)} {r.Id}"))));
                continue;
            }

            var record = candidates[0];
            matched.Add(record.Id);
            var owner = $"{Words(record.Type)} {record.Id}";
            var members = new HashSet<string>(declaredClass.Members, StringComparer.Ordinal);
            var all = new List<Member>
            {
                new(record.Type + "Id", CSharpTypes.Int, record.Id.ToString(CultureInfo.InvariantCulture)),
                new(record.Type + "Name", CSharpTypes.String, Literal(record.Name)),
            };
            all.AddRange(record.Fields);
            var shared = new List<SharedTuningName>();
            var tunings = TuningNames.Of(record.Tunings, export.Segments, [], shared);
            TuningNames.Report(context, declaredClass.Location, declaredClass.Name, owner, shared, declaredClass.Fields, tunings);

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
                    context.ReportDiagnostic(Diagnostic.Create(DeclaredName, declaredClass.Location, declaredClass.Name, member.Name, owner));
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
                    context.ReportDiagnostic(Diagnostic.Create(DeclaredName, declaredClass.Location, declaredClass.Name, TuningNames.ConstantsName, owner));
                }
                else
                {
                    TuningNames.Write(source, tunings, false, !first);
                }
            }
            TuningNames.WriteTuned(context, source, DeclaredName, declaredClass.Location, declaredClass.Name, owner, declaredClass.Tuning,
                declaredClass.Tuning.Hides(classNames),
                all.Where(c => !members.Contains(c.Name)).Select(c => new TuningField(c.Name, c.Type)),
                members.Contains(TuningNames.ConstantsName) ? [] : tunings);
            if (written.Contains(record.Type + IconSuffix))
            {
                source.Append("\n    public override string? Icon => ").Append(record.Type).Append("Icon;\n");
            }
            foreach (var trigger in record.Unresolved)
            {
                context.ReportDiagnostic(Diagnostic.Create(NoTriggerAbility, declaredClass.Location, record.Name, trigger.Hero, trigger.Ability));
            }
            if (record.Triggers.Any())
            {
                if (members.Contains(TriggerMethod))
                {
                    context.ReportDiagnostic(Diagnostic.Create(DeclaredName, declaredClass.Location, declaredClass.Name, TriggerMethod, owner));
                }
                else
                {
                    source.Append("\n    public static int? ").Append(TriggerMethod).Append("(int heroId) => heroId switch\n    {\n");
                    foreach (var trigger in record.Triggers)
                    {
                        source.Append("        ").Append(trigger.HeroId.ToString(CultureInfo.InvariantCulture)).Append(" => ")
                            .Append(trigger.AbilityId.ToString(CultureInfo.InvariantCulture)).Append(",\n");
                    }
                    source.Append("        _ => null,\n    };\n");
                }
            }
            source.Append("}\n");
            context.AddSource($"{declaredClass.Namespace.Substring(CustomizationNamespace.Length)}.{declaredClass.Name}.g.cs", SourceText.From(source.ToString(), Encoding.UTF8));
        }

        var unmatched = export.Records.Where(r => !matched.Contains(r.Id)).OrderBy(r => r.Id)
            .Select(r => new AugmentationIcon(r.Id, r.Fields.FirstOrDefault(f => f.Name == r.Type + IconSuffix)?.Literal))
            .Where(r => r.Icon != null)
            .Select(r => new TableEntry(r.Id.ToString(CultureInfo.InvariantCulture), r.Icon!));
        context.AddSource("GameIcons.g.cs", SourceText.From(GameTables.Write("GameIcons",
        [
            new GameTable("Augmentations", CSharpTypes.Int, CSharpTypes.String, false, new([.. unmatched])),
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
