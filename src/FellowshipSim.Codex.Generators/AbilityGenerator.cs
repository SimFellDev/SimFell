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
public sealed class AbilityGenerator : IIncrementalGenerator
{
    private const string EntitiesName = "entities.jsonl";
    private const string SettingsName = "settings.json";
    private const string HeroesNamespace = "FellowshipSim.Core.Heroes.";
    private const string AbilityType = "FellowshipSim.Core.Domain.Ability";

    private static readonly DiagnosticDescriptor NoAbility = new(
        "CODEX006", "A partial ability class names no ability record",
        "The partial class {0} names no ability record of hero {1} in the game data", "Codex", DiagnosticSeverity.Error, true);

    private static readonly DiagnosticDescriptor SeveralAbilities = new(
        "CODEX007", "A partial ability class names several ability records",
        "The partial class {0} names the ability records {1} of hero {2} in the game data", "Codex", DiagnosticSeverity.Error, true);

    private static readonly DiagnosticDescriptor DeclaredName = new(
        "CODEX009", "An ability constant's name is a member of the class",
        "The class {0} or a base class has a member {1}, and {1} is a constant of ability {2}; rename the member", "Codex", DiagnosticSeverity.Error, true);

    private static readonly DiagnosticDescriptor NoAbilityId = new(
        "CODEX046", "An ability class's Ability attribute names no ability record",
        "The partial class {0} has [Ability({1})], and the game data has no ability {1} of hero {2}", "Codex", DiagnosticSeverity.Error, true);

    private static readonly DiagnosticDescriptor NoBaseClass = new(
        "CODEX047", "An ability record's base ability has no partial class",
        "The partial class {0} has [Ability({1})], ability {1} has {2} ability {3}, and no partial ability class of hero {4} has ability {3}",
        "Codex", DiagnosticSeverity.Error, true);

    private const string AbilityAttributeType = "FellowshipSim.Core.Domain.AbilityAttribute";

    private sealed record Constant(string Name, string Type, string Literal, string? Field = null);

    private sealed record TuningKey(string Key, string Name, int? OwnerAbility, string Literal);

    private sealed record Record(int Id, string Name, string ClassName, EquatableArray<string> Heroes, bool HasCategory,
        EquatableArray<Constant> Fields, EquatableArray<TuningEntry> Tunings, EquatableArray<TuningKey> Keys,
        int? BaseAbility, string? BaseField, EquatableArray<int> Additional);

    private sealed record Export(EquatableArray<Record> Records, EquatableArray<HeroSegment> Segments, string? BuildDate);

    private sealed record Declared(string Namespace, string Name, string Hero, EquatableArray<string> Members, EquatableArray<string> Own,
        EquatableArray<string> Fields, EquatableArray<string> Bases, int? RecordId, Location? Location)
    {
        public string FullName => Namespace + "." + Name;

        public bool Equals(Declared? other) => other != null && Namespace == other.Namespace && Name == other.Name && Hero == other.Hero
            && Members.Equals(other.Members) && Own.Equals(other.Own) && Fields.Equals(other.Fields) && Bases.Equals(other.Bases)
            && RecordId == other.RecordId;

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
                    && NamespaceOf(c) is { } ns && ns.StartsWith(HeroesNamespace, StringComparison.Ordinal),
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
        int? recordId = type.GetAttributes()
            .FirstOrDefault(a => a.AttributeClass?.ToDisplayString() == AbilityAttributeType)?
            .ConstructorArguments.FirstOrDefault().Value as int?;
        bool ability = recordId != null;
        var members = new HashSet<string>(StringComparer.Ordinal) { type.Name };
        var bases = new List<string>();
        for (var t = type; t != null; t = t.BaseType)
        {
            string name = t.ToDisplayString();
            if (name == AbilityType) ability = true;
            if (!SymbolEqualityComparer.Default.Equals(t, type)) bases.Add(name);
            foreach (var member in t.GetMembers()) members.Add(member.Name);
        }
        if (!ability) return null;
        string ns = NamespaceOf(node)!;
        string hero = ns.Substring(HeroesNamespace.Length).Split('.')[0];
        var own = type.GetMembers().Where(m => !m.IsImplicitlyDeclared).Select(m => m.Name).Distinct().OrderBy(m => m, StringComparer.Ordinal);
        if (type.BaseType?.SpecialType == SpecialType.System_Object) bases.Clear();
        return new Declared(ns, type.Name, hero, new([.. members.OrderBy(m => m, StringComparer.Ordinal)]), new([.. own]),
            new([.. TuningNames.FieldsOf(type)]), new([.. bases]), recordId, node.Identifier.GetLocation());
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

        var records = new List<Record>();
        if (entities != null)
        {
            foreach (var line in entities.Lines)
            {
                ct.ThrowIfCancellationRequested();
                string text = line.ToString();
                if (!text.Contains("\"$type\":\"ability\"")) continue;
                AbilityDocument? ability;
                try
                {
                    ability = JsonSerializer.Deserialize<EntityDocument>(text, EntityDocuments.Options) as AbilityDocument;
                }
                catch (JsonException)
                {
                    continue;
                }
                if (ability == null) continue;
                string name = (ability.Name ?? "").Trim();
                var heroes = (ability.Heroes ?? []).Select(h => h.ToString()).ToList();
                if (name.Length == 0 || heroes.Count == 0) continue;
                var fields = FieldsOf(ability);
                var keys = FieldTuning.KeysOf(ability, fields.Select(f => f.Field).OfType<string>(), ability);
                var merged = new HashSet<string>(keys.Values.SelectMany(k => k), StringComparer.Ordinal);
                var tunings = TuningsOf(ability).Where(t => !merged.Contains(t.Key)).ToList();
                var tuningKeys = tunings.Select(t =>
                {
                    var tuning = ability.Tuning![t.Key];
                    return new TuningKey(t.Key, tuning.Name ?? t.Key, tuning.Owner is { Type: EntityType.Ability } owner ? owner.Id : null, t.Literal);
                });
                var (baseAbility, baseField) = ability.Replaces is { } replaces ? (replaces, "replaces")
                    : ability.SubcastOf is { } subcast ? (subcast, "subcastOf")
                    : ability.TriggeredBy is { } trigger ? (trigger, "triggeredBy")
                    : ((EntityReference?)null, (string?)null);
                records.Add(new Record(ability.Id, name, PascalCase(name), new([.. heroes]), ability.Category != null,
                    new([.. fields]),
                    new([.. tunings]), new([.. tuningKeys]), baseAbility?.Id, baseField,
                    new([.. (ability.AdditionalAbilities ?? []).Select(a => a.Id)])));
            }
        }
        return new Export(new([.. records.OrderBy(r => r.Id)]), HeroSegments.Of(entities, ct), buildDate);
    }

    private static List<Constant> FieldsOf(AbilityDocument a)
    {
        var fields = new List<Constant>();
        if (a.Icon is { Length: > 0 } icon)
        {
            fields.Add(new Constant("AbilityIcon", "string", Literal(Textures.Url(icon))));
        }
        if (a.Category is { } category)
        {
            fields.Add(new Constant("AbilityCategory", "global::FellowshipSim.Core.Domain.AbilityCategory",
                "global::FellowshipSim.Core.Domain.AbilityCategory." + category));
        }
        AddNumber(fields, "Cooldown", "cooldown", a.Cooldown);
        AddNumber(fields, "Charges", "charges", a.Charges);
        AddNumber(fields, "GlobalCooldown", "globalCooldown", a.GlobalCooldown);
        AddBool(fields, "GlobalCooldownScalesWithHaste", "globalCooldownScalesWithHaste", a.GlobalCooldownScalesWithHaste);
        AddNumber(fields, "CastTime", "castTime", a.CastTime);
        AddBool(fields, "CastTimeScalesWithHaste", "castTimeScalesWithHaste", a.CastTimeScalesWithHaste);
        AddNumber(fields, "ChannelTime", "channelTime", a.ChannelTime);
        AddNumber(fields, "ChannelTick", "channelTick", a.ChannelTick);
        AddNumber(fields, "Cost", "cost", a.Cost);
        if (a.Resource is { Length: > 0 } resource) fields.Add(new Constant("AbilityResource", "string", Literal(resource)));
        AddNumber(fields, "Duration", "duration", a.Duration);
        AddNumber(fields, "Period", "period", a.Period);
        AddNumber(fields, "Range", "range", a.Range);
        AddNumber(fields, "MinRange", "minRange", a.MinRange);
        AddNumber(fields, "Radius", "radius", a.Radius);
        AddNumber(fields, "MaxTargets", "maxTargets", a.MaxTargets);
        return fields;
    }

    private static void AddNumber(List<Constant> fields, string name, string field, double? value)
    {
        if (value is not { } v) return;
        bool whole = v == Math.Floor(v) && Math.Abs(v) <= int.MaxValue;
        fields.Add(new Constant("Ability" + name, whole ? "int" : "double",
            whole ? ((int)v).ToString(CultureInfo.InvariantCulture) : Number(v), field));
    }

    private static void AddBool(List<Constant> fields, string name, string field, bool? value)
    {
        if (value is not { } v) return;
        fields.Add(new Constant("Ability" + name, "bool", v ? "true" : "false", field));
    }

    private static List<TuningEntry> TuningsOf(AbilityDocument ability) =>
        TuningNames.Entries(ability.Tuning, v => ValueOf(v) is { } value ? (value.Type, value.Literal, false) : null);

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

    private static void Write(SourceProductionContext context, Export export, ImmutableArray<Declared> declared)
    {
        var versions = new HashSet<int>(export.Records.SelectMany(r => r.Additional));
        versions.UnionWith(export.Records.Where(r => r.BaseAbility != null).Select(r => r.Id));
        var byClass = export.Records.Where(r => !versions.Contains(r.Id)).ToLookup(r => r.ClassName);
        var byId = export.Records.ToLookup(r => r.Id);
        var written = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
        var classOf = new Dictionary<(int Id, string Hero), (Declared Class, Record Record)>();
        var classes = declared.GroupBy(d => (d.Namespace, d.Name)).Select(g => g.First()).ToList();

        foreach (var d in classes.Where(d => d.RecordId == null)
                     .OrderBy(d => d.Bases.Count()).ThenBy(d => d.Namespace, StringComparer.Ordinal).ThenBy(d => d.Name, StringComparer.Ordinal))
        {
            var candidates = byClass[d.Name].Where(r => r.Heroes.Contains(d.Hero)).ToList();
            var picked = candidates.Count == 1 ? candidates : candidates.Where(r => r.HasCategory).ToList();
            if (candidates.Count == 0)
            {
                context.ReportDiagnostic(Diagnostic.Create(NoAbility, d.Location, d.Name, d.Hero));
                continue;
            }
            if (picked.Count != 1)
            {
                context.ReportDiagnostic(Diagnostic.Create(SeveralAbilities, d.Location, d.Name, string.Join(", ", candidates.Select(r => r.Id)), d.Hero));
                continue;
            }
            WriteClass(context, export, d, picked[0], null, null, written);
            classOf[(picked[0].Id, d.Hero)] = (d, picked[0]);
        }

        var pending = new List<(Declared Class, Record Record)>();
        foreach (var d in classes.Where(d => d.RecordId != null).OrderBy(d => d.Namespace, StringComparer.Ordinal).ThenBy(d => d.Name, StringComparer.Ordinal))
        {
            if (byId[d.RecordId!.Value].FirstOrDefault(r => r.Heroes.Contains(d.Hero)) is { } record) pending.Add((d, record));
            else context.ReportDiagnostic(Diagnostic.Create(NoAbilityId, d.Location, d.Name, d.RecordId, d.Hero));
        }
        while (pending.Count > 0)
        {
            var ready = pending.Where(p => p.Record.BaseAbility is not { } b || classOf.ContainsKey((b, p.Class.Hero))).ToList();
            if (ready.Count == 0)
            {
                foreach (var (d, record) in pending)
                {
                    context.ReportDiagnostic(Diagnostic.Create(NoBaseClass, d.Location, d.Name, record.Id, record.BaseField, record.BaseAbility, d.Hero));
                }
                break;
            }
            foreach (var (d, record) in ready)
            {
                var (baseClass, baseRecord) = record.BaseAbility is { } b ? classOf[(b, d.Hero)] : default;
                WriteClass(context, export, d, record, baseClass, baseRecord, written);
                classOf[(record.Id, d.Hero)] = (d, record);
                pending.Remove((d, record));
            }
        }
    }

    private static List<Constant> ConstantsOf(Record record)
    {
        var constants = new List<Constant>
        {
            new("AbilityId", "int", record.Id.ToString(CultureInfo.InvariantCulture)),
            new("AbilityName", "string", Literal(record.Name)),
        };
        constants.AddRange(record.Fields);
        return constants;
    }

    private static void WriteClass(SourceProductionContext context, Export export, Declared d, Record record,
        Declared? baseClass, Record? baseRecord, Dictionary<string, HashSet<string>> written)
    {
        var members = new HashSet<string>(d.Members, StringComparer.Ordinal);
        var own = new HashSet<string>(d.Own, StringComparer.Ordinal);
        var constants = ConstantsOf(record);
        var tuningEntries = record.Tunings.ToList();
        if (baseClass != null && baseRecord != null)
        {
            members.UnionWith(baseClass.Members);
            var baseConstants = ConstantsOf(baseRecord).ToDictionary(c => c.Name, StringComparer.Ordinal);
            constants = [.. constants.Where(c => c.Name == "AbilityId"
                || (!own.Contains(c.Name) && !(baseConstants.TryGetValue(c.Name, out var b) && b.Type == c.Type && b.Literal == c.Literal)))];
            var inheritedKeys = new HashSet<string>(record.Keys.Where(k => baseRecord.Keys.Any(b => b.Literal == k.Literal
                && (b.Key == k.Key || (k.OwnerAbility == baseRecord.Id && b.Key == k.Name)))).Select(k => k.Key), StringComparer.Ordinal);
            tuningEntries = [.. tuningEntries.Where(t => !inheritedKeys.Contains(t.Key))];
        }
        var shared = new List<(string Name, string First, string Second)>();
        var tunings = TuningNames.Of(tuningEntries, export.Segments, [d.Hero], shared);
        TuningNames.Report(context, d.Location, d.Name, $"ability {record.Id}", shared, d.Fields, tunings);

        var source = new StringBuilder()
            .Append("// <auto-generated> by FellowshipSim.Codex.Generators from the game data")
            .Append(export.BuildDate != null ? $" of {export.BuildDate}" : "").Append(". </auto-generated>\n")
            .Append("#nullable enable\n")
            .Append("namespace ").Append(d.Namespace).Append(";\n\n")
            .Append("partial class ").Append(d.Name);
        if (baseClass != null && !d.Bases.Any()) source.Append(" : global::").Append(baseClass.FullName);
        source.Append("\n{\n");
        var inherited = new HashSet<string>(d.Bases.Where(written.ContainsKey).SelectMany(b => written[b]), StringComparer.Ordinal);
        if (baseClass != null && written.TryGetValue(baseClass.FullName, out var baseNames)) inherited.UnionWith(baseNames);
        var names = new HashSet<string>(StringComparer.Ordinal);
        foreach (var constant in constants)
        {
            if (members.Contains(constant.Name))
            {
                context.ReportDiagnostic(Diagnostic.Create(DeclaredName, d.Location, d.Name, constant.Name, record.Id));
                continue;
            }
            if (names.Count > 0) source.Append('\n');
            names.Add(constant.Name);
            source.Append("    public ").Append(inherited.Contains(constant.Name) ? "new " : "").Append("const ").Append(constant.Type).Append(' ')
                .Append(constant.Name).Append(" = ").Append(constant.Literal).Append(";\n");
        }
        if (tunings.Count > 0)
        {
            if (members.Contains("Constants"))
            {
                context.ReportDiagnostic(Diagnostic.Create(DeclaredName, d.Location, d.Name, "Constants", record.Id));
            }
            else
            {
                TuningNames.Write(source, tunings, inherited.Contains("Constants"), names.Count > 0);
                names.Add("Constants");
            }
        }
        source.Append("}\n");
        names.UnionWith(inherited);
        written[d.FullName] = names;
        context.AddSource($"{d.Namespace.Substring(HeroesNamespace.Length)}.{d.Name}.g.cs", SourceText.From(source.ToString(), Encoding.UTF8));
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
