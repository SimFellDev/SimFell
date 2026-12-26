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
public sealed class AbilityGenerator : IIncrementalGenerator
{
    private const string HeroesNamespace = "FellowshipSim.Core.Heroes.";
    private const string AbilityType = "FellowshipSim.Core.Domain.Ability";
    private const string FieldPrefix = "Ability";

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
    private const string AbilityIdName = "AbilityId";

    private sealed record Constant(string Name, string Type, string Literal, string? Field = null);

    private sealed record TuningKey(string Key, string Name, int? OwnerAbility, string Literal);

    private sealed record Record(int Id, string Name, string ClassName, EquatableArray<string> Heroes, bool HasCategory,
        EquatableArray<Constant> Fields, EquatableArray<TuningEntry> Tunings, EquatableArray<TuningKey> Keys,
        int? BaseAbility, string? BaseField, EquatableArray<int> Additional);

    private sealed record Export(EquatableArray<Record> Records, EquatableArray<HeroSegment> Segments, string? BuildDate);

    private sealed record Declared(string Namespace, string Name, string Hero, EquatableArray<string> Members, EquatableArray<string> Own,
        EquatableArray<string> Fields, EquatableArray<string> Bases, DeclaredTuning Tuning, int? RecordId, Location? Location)
    {
        public string FullName => Namespace + "." + Name;

        public bool Equals(Declared? other) => other != null && Namespace == other.Namespace && Name == other.Name && Hero == other.Hero
            && Members.Equals(other.Members) && Own.Equals(other.Own) && Fields.Equals(other.Fields) && Bases.Equals(other.Bases)
            && Tuning.Equals(other.Tuning) && RecordId == other.RecordId;

        public override int GetHashCode() => HashCode.Combine(Namespace, Name);
    }

    private readonly record struct BaseAbilityReference(EntityReference? Ability, string? Field);

    private readonly record struct RecordHero(int Id, string Hero);

    private readonly record struct AbilityClass(Declared Class, Record Ability);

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
        var recordId = type.GetAttributes()
            .FirstOrDefault(a => a.AttributeClass?.ToDisplayString() == AbilityAttributeType)?
            .ConstructorArguments.FirstOrDefault().Value as int?;
        var ability = recordId != null;
        var members = new HashSet<string>(StringComparer.Ordinal) { type.Name };
        var bases = new List<string>();
        for (var t = type; t != null; t = t.BaseType)
        {
            var name = t.ToDisplayString();
            if (name == AbilityType) ability = true;
            if (!SymbolEqualityComparer.Default.Equals(t, type)) bases.Add(name);
            foreach (var member in t.GetMembers()) members.Add(member.Name);
        }
        if (!ability) return null;
        var namespaceName = NamespaceOf(node)!;
        var hero = namespaceName.Substring(HeroesNamespace.Length).Split('.')[0];
        var own = type.GetMembers().Where(m => !m.IsImplicitlyDeclared).Select(m => m.Name).Distinct().OrderBy(m => m, StringComparer.Ordinal);
        if (type.BaseType?.SpecialType == SpecialType.System_Object) bases.Clear();
        return new Declared(namespaceName, type.Name, hero, new([.. members.OrderBy(m => m, StringComparer.Ordinal)]), new([.. own]),
            new([.. TuningNames.FieldsOf(type)]), new([.. bases]), DeclaredTuning.Of(type), recordId, node.Identifier.GetLocation());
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
            var abilities = new List<AbilityDocument>();
            var granting = new Dictionary<int, List<EffectDocument>>();
            foreach (var line in entities.Lines)
            {
                ct.ThrowIfCancellationRequested();
                var text = line.ToString();
                if (!text.Contains(AbilityMarker) && !text.StartsWith(EffectLineStart, StringComparison.Ordinal)) continue;
                try
                {
                    switch (JsonSerializer.Deserialize<EntityDocument>(text, EntityDocuments.Options))
                    {
                        case AbilityDocument read:
                            abilities.Add(read);
                            break;
                        case EffectDocument effect:
                            foreach (var granted in (effect.Grants ?? []).Where(g => g.Type == EntityType.Ability))
                            {
                                if (!granting.TryGetValue(granted.Id, out var effects)) granting[granted.Id] = effects = [];
                                effects.Add(effect);
                            }
                            break;
                    }
                }
                catch (JsonException)
                {
                    continue;
                }
            }
            foreach (var ability in abilities)
            {
                ct.ThrowIfCancellationRequested();
                var name = (ability.Name ?? "").Trim();
                var heroes = (ability.Heroes ?? []).Select(h => h.ToString()).ToList();
                if (name.Length == 0 || heroes.Count == 0) continue;
                var fields = FieldsOf(ability, GrantingEffect(ability, name, granting));
                var keys = FieldTuning.KeysOf(ability, fields.Select(f => f.Field).OfType<string>(), ability);
                var merged = new HashSet<string>(keys.Values.SelectMany(k => k), StringComparer.Ordinal);
                var tunings = TuningsOf(ability).Where(t => !merged.Contains(t.Key)).ToList();
                var tuningKeys = tunings.Select(t =>
                {
                    var tuning = ability.Tuning![t.Key];
                    return new TuningKey(t.Key, tuning.Name ?? t.Key, tuning.Owner is { Type: EntityType.Ability } owner ? owner.Id : null, t.Literal);
                });
                var (baseAbility, baseField) = ability.Replaces is { } replaces ? new BaseAbilityReference(replaces, "replaces")
                    : ability.SubcastOf is { } subcast ? new BaseAbilityReference(subcast, "subcastOf")
                    : ability.TriggeredBy is { } trigger ? new BaseAbilityReference(trigger, "triggeredBy")
                    : default;
                records.Add(new Record(ability.Id, name, PascalCase(name), new([.. heroes]), ability.Category != null,
                    new([.. fields]),
                    new([.. tunings]), new([.. tuningKeys]), baseAbility?.Id, baseField,
                    new([.. (ability.AdditionalAbilities ?? []).Select(a => a.Id)])));
            }
        }
        return new Export(new([.. records.OrderBy(r => r.Id)]), HeroSegments.Of(entities, ct), buildDate);
    }

    private static EffectDocument? GrantingEffect(AbilityDocument ability, string name, Dictionary<int, List<EffectDocument>> granting) =>
        ability.Duration == null && ability.Period == null && granting.TryGetValue(ability.Id, out var effects)
        && effects.Where(e => e.Infinite != true && (e.Name ?? "").Trim() == name).ToList() is [var effect]
            ? effect
            : null;

    private static List<Constant> FieldsOf(AbilityDocument ability, EffectDocument? granting)
    {
        var fields = new List<Constant>();
        if (ability.Icon is { Length: > 0 } icon)
        {
            fields.Add(new Constant("AbilityIcon", CSharpTypes.String, Literal(Textures.Url(icon))));
        }
        if (ability.Category is { } category)
        {
            fields.Add(new Constant("AbilityCategory", "global::FellowshipSim.Core.Domain.AbilityCategory",
                "global::FellowshipSim.Core.Domain.AbilityCategory." + category));
        }
        AddNumber(fields, "Cooldown", "cooldown", ability.Cooldown);
        AddNumber(fields, "Charges", "charges", ability.Charges);
        AddNumber(fields, "GlobalCooldown", "globalCooldown", ability.GlobalCooldown);
        AddBool(fields, "GlobalCooldownScalesWithHaste", "globalCooldownScalesWithHaste", ability.GlobalCooldownScalesWithHaste);
        AddNumber(fields, "CastTime", "castTime", ability.CastTime);
        AddBool(fields, "CastTimeScalesWithHaste", "castTimeScalesWithHaste", ability.CastTimeScalesWithHaste);
        AddNumber(fields, "ChannelTime", "channelTime", ability.ChannelTime);
        AddNumber(fields, "ChannelTick", "channelTick", ability.ChannelTick);
        AddNumber(fields, "Cost", "cost", ability.Cost);
        if (ability.Resource is { Length: > 0 } resource) fields.Add(new Constant("AbilityResource", CSharpTypes.String, Literal(resource)));
        AddNumber(fields, "Duration", "duration", ability.Duration ?? granting?.Duration);
        AddNumber(fields, "Period", "period", ability.Period ?? granting?.Period);
        AddNumber(fields, "Range", "range", ability.Range);
        AddNumber(fields, "MinRange", "minRange", ability.MinRange);
        AddNumber(fields, "Radius", "radius", ability.Radius);
        AddNumber(fields, "MaxTargets", "maxTargets", ability.MaxTargets);
        return fields;
    }

    private static void AddNumber(List<Constant> fields, string name, string field, double? value)
    {
        if (value is not { } number) return;
        var whole = number == Math.Floor(number) && Math.Abs(number) <= int.MaxValue;
        fields.Add(new Constant(FieldPrefix + name, whole ? CSharpTypes.Int : CSharpTypes.Double,
            whole ? ((int)number).ToString(CultureInfo.InvariantCulture) : Number(number), field));
    }

    private static void AddBool(List<Constant> fields, string name, string field, bool? value)
    {
        if (value is not { } flag) return;
        fields.Add(new Constant(FieldPrefix + name, CSharpTypes.Bool, flag ? CSharpKeywords.True : CSharpKeywords.False, field));
    }

    private static List<TuningEntry> TuningsOf(AbilityDocument ability) =>
        TuningNames.Entries(ability.Tuning, ValueOf);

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
        var versions = new HashSet<int>(export.Records.SelectMany(r => r.Additional));
        versions.UnionWith(export.Records.Where(r => r.BaseAbility != null).Select(r => r.Id));
        var byClass = export.Records.Where(r => !versions.Contains(r.Id)).ToLookup(r => r.ClassName);
        var byId = export.Records.ToLookup(r => r.Id);
        var written = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
        var classOf = new Dictionary<RecordHero, AbilityClass>();
        var classes = declared.GroupBy(d => new ClassKey(d.Namespace, d.Name)).Select(g => g.First()).Where(d => !d.Tuning.IsHandWritten).ToList();

        foreach (var declaredClass in classes.Where(d => d.RecordId == null)
                     .OrderBy(d => d.Bases.Count()).ThenBy(d => d.Namespace, StringComparer.Ordinal).ThenBy(d => d.Name, StringComparer.Ordinal))
        {
            var candidates = byClass[declaredClass.Name].Where(r => r.Heroes.Contains(declaredClass.Hero)).ToList();
            var picked = candidates.Count == 1 ? candidates : candidates.Where(r => r.HasCategory).ToList();
            if (candidates.Count == 0)
            {
                context.ReportDiagnostic(Diagnostic.Create(NoAbility, declaredClass.Location, declaredClass.Name, declaredClass.Hero));
                continue;
            }
            if (picked.Count != 1)
            {
                context.ReportDiagnostic(Diagnostic.Create(SeveralAbilities, declaredClass.Location, declaredClass.Name, string.Join(", ", candidates.Select(r => r.Id)), declaredClass.Hero));
                continue;
            }
            WriteClass(context, export, declaredClass, picked[0], null, null, written);
            classOf[new RecordHero(picked[0].Id, declaredClass.Hero)] = new AbilityClass(declaredClass, picked[0]);
        }

        var pending = new List<AbilityClass>();
        foreach (var declaredClass in classes.Where(d => d.RecordId != null).OrderBy(d => d.Namespace, StringComparer.Ordinal).ThenBy(d => d.Name, StringComparer.Ordinal))
        {
            if (byId[declaredClass.RecordId!.Value].FirstOrDefault(r => r.Heroes.Contains(declaredClass.Hero)) is { } record) pending.Add(new AbilityClass(declaredClass, record));
            else context.ReportDiagnostic(Diagnostic.Create(NoAbilityId, declaredClass.Location, declaredClass.Name, declaredClass.RecordId, declaredClass.Hero));
        }
        while (pending.Count > 0)
        {
            var ready = pending.Where(p => p.Ability.BaseAbility is not { } baseAbilityId || classOf.ContainsKey(new RecordHero(baseAbilityId, p.Class.Hero))).ToList();
            if (ready.Count == 0)
            {
                foreach (var (declaredClass, record) in pending)
                {
                    context.ReportDiagnostic(Diagnostic.Create(NoBaseClass, declaredClass.Location, declaredClass.Name, record.Id, record.BaseField, record.BaseAbility, declaredClass.Hero));
                }
                break;
            }
            foreach (var (declaredClass, record) in ready)
            {
                var (baseClass, baseRecord) = record.BaseAbility is { } baseAbilityId ? classOf[new RecordHero(baseAbilityId, declaredClass.Hero)] : default;
                WriteClass(context, export, declaredClass, record, baseClass, baseRecord, written);
                classOf[new RecordHero(record.Id, declaredClass.Hero)] = new AbilityClass(declaredClass, record);
                pending.Remove(new AbilityClass(declaredClass, record));
            }
        }
    }

    private static List<Constant> ConstantsOf(Record record)
    {
        var constants = new List<Constant>
        {
            new(AbilityIdName, CSharpTypes.Int, record.Id.ToString(CultureInfo.InvariantCulture)),
            new("AbilityName", CSharpTypes.String, Literal(record.Name)),
        };
        constants.AddRange(record.Fields);
        return constants;
    }

    private static void WriteClass(SourceProductionContext context, Export export, Declared declaredClass, Record record,
        Declared? baseClass, Record? baseRecord, Dictionary<string, HashSet<string>> written)
    {
        var members = new HashSet<string>(declaredClass.Members, StringComparer.Ordinal);
        var own = new HashSet<string>(declaredClass.Own, StringComparer.Ordinal);
        var constants = ConstantsOf(record);
        var tuningEntries = record.Tunings.ToList();
        if (baseClass != null && baseRecord != null)
        {
            members.UnionWith(baseClass.Members);
            var baseConstants = ConstantsOf(baseRecord).ToDictionary(c => c.Name, StringComparer.Ordinal);
            constants = [.. constants.Where(c => c.Name == AbilityIdName
                || (!own.Contains(c.Name) && !(baseConstants.TryGetValue(c.Name, out var baseConstant) && baseConstant.Type == c.Type && baseConstant.Literal == c.Literal)))];
            var inheritedKeys = new HashSet<string>(record.Keys.Where(k => baseRecord.Keys.Any(b => b.Literal == k.Literal
                && (b.Key == k.Key || (k.OwnerAbility == baseRecord.Id && b.Key == k.Name)))).Select(k => k.Key), StringComparer.Ordinal);
            tuningEntries = [.. tuningEntries.Where(t => !inheritedKeys.Contains(t.Key))];
        }
        var shared = new List<SharedTuningName>();
        var tunings = TuningNames.Of(tuningEntries, export.Segments, [declaredClass.Hero], shared);
        TuningNames.Report(context, declaredClass.Location, declaredClass.Name, $"ability {record.Id}", shared, declaredClass.Fields, tunings);

        var source = new StringBuilder()
            .Append("// <auto-generated> by FellowshipSim.Codex.Generators from the game data")
            .Append(export.BuildDate != null ? $" of {export.BuildDate}" : "").Append(". </auto-generated>\n")
            .Append("#nullable enable\n")
            .Append("namespace ").Append(declaredClass.Namespace).Append(";\n\n")
            .Append("partial class ").Append(declaredClass.Name);
        if (baseClass != null && !declaredClass.Bases.Any()) source.Append(" : global::").Append(baseClass.FullName);
        source.Append("\n{\n");
        var inherited = new HashSet<string>(declaredClass.Bases.Where(written.ContainsKey).SelectMany(b => written[b]), StringComparer.Ordinal);
        if (baseClass != null && written.TryGetValue(baseClass.FullName, out var baseNames)) inherited.UnionWith(baseNames);
        var names = new HashSet<string>(StringComparer.Ordinal);
        foreach (var constant in constants)
        {
            if (members.Contains(constant.Name))
            {
                context.ReportDiagnostic(Diagnostic.Create(DeclaredName, declaredClass.Location, declaredClass.Name, constant.Name, record.Id));
                continue;
            }
            if (names.Count > 0) source.Append('\n');
            names.Add(constant.Name);
            source.Append("    public ").Append(inherited.Contains(constant.Name) ? "new " : "").Append("const ").Append(constant.Type).Append(' ')
                .Append(constant.Name).Append(" = ").Append(constant.Literal).Append(";\n");
        }
        if (tunings.Count > 0)
        {
            if (members.Contains(TuningNames.ConstantsName))
            {
                context.ReportDiagnostic(Diagnostic.Create(DeclaredName, declaredClass.Location, declaredClass.Name, TuningNames.ConstantsName, record.Id));
            }
            else
            {
                TuningNames.Write(source, tunings, inherited.Contains(TuningNames.ConstantsName), names.Count > 0);
                names.Add(TuningNames.ConstantsName);
            }
        }
        var hides = declaredClass.Tuning.IsInherited || inherited.Contains(TuningNames.TuningName);
        TuningNames.WriteTuned(context, source, DeclaredName, declaredClass.Location, declaredClass.Name, record.Id, declaredClass.Tuning, hides,
            constants.Where(c => names.Contains(c.Name) && !TuningNames.OverrideFieldNames.Contains(c.Name)).Select(c => new TuningField(c.Name, c.Type)),
            names.Contains(TuningNames.ConstantsName) ? tunings : []);
        names.UnionWith(TuningNames.TunedNames);
        source.Append("}\n");
        names.UnionWith(inherited);
        written[declaredClass.FullName] = names;
        context.AddSource($"{declaredClass.Namespace.Substring(HeroesNamespace.Length)}.{declaredClass.Name}.g.cs", SourceText.From(source.ToString(), Encoding.UTF8));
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
