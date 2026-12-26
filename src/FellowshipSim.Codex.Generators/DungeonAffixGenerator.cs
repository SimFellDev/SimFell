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
public sealed class DungeonAffixGenerator : IIncrementalGenerator
{
    private const string AffixType = "FellowshipSim.Core.Dungeons.Affixes.DungeonAffix";
    private const string AffixNamespace = "FellowshipSim.Core.Dungeons.Affixes";
    private const string DungeonAffixLineStart = "{\"$type\":\"dungeon-affix\"";
    private const string ReductionFormat = "reduction";
    private const string SecondsUnit = "seconds";
    private const string AffixIconName = "AffixIcon";
    private const string AffixDescriptionName = "AffixDescription";
    private const int PercentPerFraction = 100;
    private const int PercentDecimals = 4;
    private const string ConstantsRowKind = "ConstantsRow";
    private const char RowSeparator = '.';
    private const string AbilityIdSuffix = "AbilityId";
    private const string EffectIdSuffix = "EffectId";

    private static readonly DiagnosticDescriptor NoRecord = new(
        "CODEX048", "A partial dungeon affix class names no dungeon affix record",
        "The partial class {0} names no dungeon affix record in the game data", "Codex", DiagnosticSeverity.Error, true);

    private static readonly DiagnosticDescriptor SeveralRecords = new(
        "CODEX049", "A partial dungeon affix class names several dungeon affix records",
        "The partial class {0} names the dungeon affix records {1} in the game data", "Codex", DiagnosticSeverity.Error, true);

    private static readonly DiagnosticDescriptor SharedEffectName = new(
        "CODEX050", "Several effects of a dungeon affix have one name",
        "Dungeon affix {0} has effects {1} of one name; the class has no constants {2}", "Codex", DiagnosticSeverity.Warning, true);

    private static readonly DiagnosticDescriptor DeclaredName = new(
        "CODEX051", "A dungeon affix constant's name is a member of the class",
        "The class {0} or a base class has a member {1}, and {1} is a constant of dungeon affix {2}; rename the member", "Codex", DiagnosticSeverity.Error, true);

    private sealed record Constant(string Name, string Type, string Literal);

    private sealed record Record(int Id, string Name, string ClassName, EquatableArray<Constant> Fields, EquatableArray<TuningEntry> Tunings,
        EquatableArray<string> SharedNames);

    private sealed record Export(EquatableArray<Record> Records, string? BuildDate);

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
                    && NamespaceOf(declaration) is { } namespaceName && namespaceName.StartsWith(AffixNamespace, StringComparison.Ordinal),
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
        var affix = false;
        var members = new HashSet<string>(StringComparer.Ordinal) { type.Name };
        for (var t = type; t != null; t = t.BaseType)
        {
            if (!SymbolEqualityComparer.Default.Equals(t, type) && t.ToDisplayString() == AffixType) affix = true;
            foreach (var member in t.GetMembers()) members.Add(member.Name);
        }
        if (!affix) return null;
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

        var affixes = new List<DungeonAffixDocument>();
        var abilities = new Dictionary<int, AbilityDocument>();
        var effects = new Dictionary<int, EffectDocument>();
        var creatures = new List<CreatureDocument>();
        if (entities != null)
        {
            foreach (var line in entities.Lines)
            {
                ct.ThrowIfCancellationRequested();
                var text = line.ToString();
                if (!text.StartsWith(DungeonAffixLineStart, StringComparison.Ordinal)
                    && !text.StartsWith(AbilityLineStart, StringComparison.Ordinal)
                    && !text.StartsWith(EffectLineStart, StringComparison.Ordinal)
                    && !text.StartsWith(CreatureLineStart, StringComparison.Ordinal)) continue;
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
                    case DungeonAffixDocument affixDocument when (affixDocument.Name ?? "").Trim().Length > 0: affixes.Add(affixDocument); break;
                    case AbilityDocument abilityDocument: abilities[abilityDocument.Id] = abilityDocument; break;
                    case EffectDocument effectDocument: effects[effectDocument.Id] = effectDocument; break;
                    case CreatureDocument creatureDocument: creatures.Add(creatureDocument); break;
                }
            }
        }

        var records = new List<Record>();
        foreach (var affix in affixes.OrderBy(a => a.Id))
        {
            var name = affix.Name!.Trim();
            var fields = new List<Constant>
            {
                new("AffixId", CSharpTypes.Int, Int(affix.Id)),
                new("AffixName", CSharpTypes.String, Literal(name)),
            };
            if (affix.Icon is { Length: > 0 } icon)
            {
                fields.Add(new(AffixIconName, CSharpTypes.String, Literal(Textures.Url(icon))));
            }
            if (affix.Description is { Length: > 0 } description)
            {
                var untagged = System.Text.RegularExpressions.Regex.Replace(WithPlaceholders(description, affix.Placeholders), "<[^>]*>", "").Replace("\r\n", "\n").Trim();
                fields.Add(new(AffixDescriptionName, CSharpTypes.String, Literal(untagged).Replace("\n", "\\n")));
            }
            var tunings = new List<TuningEntry>();
            var effectIds = new List<int>();
            void AddEffects(IEnumerable<EntityReference>? references)
            {
                foreach (var effectReference in references ?? [])
                {
                    if (effectReference.Type == EntityType.Effect && !effectIds.Contains(effectReference.Id)) effectIds.Add(effectReference.Id);
                }
            }
            AddEffects(affix.Applies);

            var granted = (affix.Grants ?? []).Where(g => g.Type == EntityType.Ability).ToList();
            if (granted is [{ } grant] && abilities.TryGetValue(grant.Id, out var ability))
            {
                fields.Add(new("AffixAbilityId", CSharpTypes.Int, Int(ability.Id)));
                AddEffects(ability.Applies);
                AddEffects(ability.Parts);
                tunings.AddRange(TuningsOf(ability, ""));
                AddNumber(fields, "AffixAbilityDuration", ability.Duration);
                foreach (var owned in OwnedAbilities(ability, abilities))
                {
                    var abilityName = AbilityName(owned, effects);
                    tunings.AddRange(TuningsOf(owned, abilityName + "."));
                    var prefix = PascalCase(abilityName);
                    fields.Add(new(prefix + AbilityIdSuffix, CSharpTypes.Int, Int(owned.Id)));
                    foreach (var granting in effectIds.Where(effects.ContainsKey).Select(id => effects[id])
                                 .Where(e => (e.Grants ?? []).Any(g => g.Type == EntityType.Ability && g.Id == owned.Id)))
                    {
                        fields.Add(new(prefix + EffectIdSuffix, CSharpTypes.Int, Int(granting.Id)));
                        AddNumber(fields, prefix + "Duration", granting.Duration);
                        AddNumber(fields, prefix + "Period", granting.Period ?? owned.Period);
                        if (granting.MaxStacks is { } stacks) fields.Add(new(prefix + "MaxStacks", CSharpTypes.Int, Int(stacks)));
                    }
                }
            }
            else if (granted.Count == 0 && TabledAbilities(affix, abilities, effects, creatures).ToList() is { Count: > 0 } tabledAbilities)
            {
                foreach (var reference in (affix.Applies ?? []).Where(r => r.Type == EntityType.Effect && effects.ContainsKey(r.Id)))
                {
                    tunings.AddRange(TuningNames.Entries(effects[reference.Id].Tuning, ValueOf));
                }
                foreach (var tabled in tabledAbilities)
                {
                    AddEffects(tabled.Applies);
                    AddEffects(tabled.Parts);
                    var abilityName = AbilityName(tabled, effects);
                    tunings.AddRange(TuningsOf(tabled, abilityName + "."));
                    var prefix = PascalCase(abilityName);
                    fields.Add(new(prefix + AbilityIdSuffix, CSharpTypes.Int, Int(tabled.Id)));
                    AddNumber(fields, prefix + "CastTime", tabled.CastTime);
                }
            }

            var applied = new HashSet<int>((affix.Applies ?? []).Where(r => r.Type == EntityType.Effect).Select(r => r.Id));
            foreach (var creature in creatures.Where(c => (c.Passives ?? []).Any(p => p.Ability is { Type: EntityType.Effect } effectReference && applied.Contains(effectReference.Id))).OrderBy(c => c.Id))
            {
                foreach (var entry in (creature.Abilities ?? []).Concat(creature.Passives ?? []))
                {
                    if (entry.Ability is not { } reference) continue;
                    if (reference.Type == EntityType.Effect)
                    {
                        if (!effectIds.Contains(reference.Id)) effectIds.Add(reference.Id);
                        continue;
                    }
                    if (reference.Type != EntityType.Ability || !abilities.TryGetValue(reference.Id, out var creatureAbility)) continue;
                    AddEffects(creatureAbility.Applies);
                    var abilityName = AbilityName(creatureAbility, effects);
                    tunings.AddRange(TuningsOf(creatureAbility, abilityName + "."));
                    if (!(creature.Abilities ?? []).Contains(entry)) continue;
                    var prefix = PascalCase(abilityName);
                    fields.Add(new(prefix + AbilityIdSuffix, CSharpTypes.Int, Int(creatureAbility.Id)));
                    AddNumber(fields, prefix + "CastTime", creatureAbility.CastTime);
                    AddCooldown(fields, prefix + "InitialCooldown", entry.InitialCooldown);
                    AddCooldown(fields, prefix + "Cooldown", entry.Cooldown);
                    AddCooldown(fields, prefix + "InterruptCooldown", entry.InterruptCooldown);
                    AddCooldown(fields, prefix + "CcCooldown", entry.CCCooldown);
                }
            }

            var named = effectIds.Where(effects.ContainsKey).Select(id => effects[id]).Where(e => (e.Name ?? "").Trim().Length > 0).ToList();
            var shared = new List<string>();
            foreach (var group in named.GroupBy(e => PascalCase(e.Name!.Trim())))
            {
                if (group.Count() > 1)
                {
                    shared.Add($"{group.Key}|{string.Join(", ", group.Select(e => e.Id))}");
                    continue;
                }
                var effect = group.First();
                var prefix = group.Key;
                fields.Add(new(prefix + EffectIdSuffix, CSharpTypes.Int, Int(effect.Id)));
                if (effect.Infinite != true) AddNumber(fields, prefix + "Duration", effect.Duration);
                if (effect.MaxStacks is { } stacks) fields.Add(new(prefix + "MaxStacks", CSharpTypes.Int, Int(stacks)));
                var modifiers = (effect.Modifiers ?? []).Where(m => m.Value != null && (m.Attribute ?? "").Length > 0).ToList();
                foreach (var modifier in modifiers.GroupBy(m => m.Attribute!).Where(g => g.Count() == 1).Select(g => g.First()))
                {
                    AddNumber(fields, prefix + PascalCase(modifier.Attribute!), modifier.Value);
                }
            }
            records.Add(new Record(affix.Id, name, PascalCase(name), new([.. fields]), new([.. tunings]), new([.. shared])));
        }
        return new Export(new([.. records]), buildDate);
    }

    private static string WithPlaceholders(string description, IReadOnlyList<Placeholder>? placeholders)
    {
        foreach (var placeholder in placeholders ?? [])
        {
            if (placeholder.Key is { Length: > 0 } key && PlaceholderText(placeholder) is { } text) description = description.Replace($"{{{key}}}", text);
        }
        return description;
    }

    private static string? PlaceholderText(Placeholder placeholder)
    {
        if (placeholder.Value is not { } value) return null;
        string Percent(double share) => Number(Math.Round(share * PercentPerFraction, PercentDecimals)) + "%";
        if (placeholder.Format == ReductionFormat) return Percent(1 - value);
        if (placeholder.Percent == true) return Percent(placeholder.Multiplies == true ? value - 1 : value);
        return placeholder.Unit == SecondsUnit ? Number(value) + " seconds" : Number(value);
    }

    private static IEnumerable<AbilityDocument> TabledAbilities(DungeonAffixDocument affix, Dictionary<int, AbilityDocument> abilities,
        Dictionary<int, EffectDocument> effects, List<CreatureDocument> creatures)
    {
        var tables = new HashSet<string>(StringComparer.Ordinal);
        foreach (var reference in (affix.Applies ?? []).Where(r => r.Type == EntityType.Effect && effects.ContainsKey(r.Id)))
        {
            tables.UnionWith(ConstantsTables(effects[reference.Id]));
        }
        var owned = creatures.SelectMany(c => (c.Abilities ?? []).Concat(c.Passives ?? []))
            .Select(e => e.Ability).Where(r => r is { Type: EntityType.Ability } && abilities.ContainsKey(r.Id)).Select(r => abilities[r!.Id]);
        tables.ExceptWith(owned.SelectMany(ConstantsTables));
        if (tables.Count == 0) return [];
        return abilities.Values.Where(a => ConstantsTables(a).Any(tables.Contains)).OrderBy(a => a.Id);
    }

    private static IEnumerable<AbilityDocument> OwnedAbilities(AbilityDocument ability, Dictionary<int, AbilityDocument> abilities) =>
        (ability.Grants ?? [])
            .Where(g => g.Type == EntityType.Ability && g.Id != ability.Id && abilities.ContainsKey(g.Id)
                && ability.Tuning != null && ability.Tuning.Any(t => t.Value.Owner is { Type: EntityType.Ability } owner && owner.Id == g.Id))
            .Select(g => abilities[g.Id])
            .OrderBy(a => a.Id);

    private static IEnumerable<string> ConstantsTables(EntityDocument record) =>
        (record.FieldSources ?? new Dictionary<string, FieldSource>()).Values
            .Where(s => s.Kind == ConstantsRowKind)
            .SelectMany(s => s.Rows)
            .Select(row => row.Split(RowSeparator)[0]);

    private static string AbilityName(AbilityDocument ability, Dictionary<int, EffectDocument> effects)
    {
        if ((ability.Name ?? "").Trim() is { Length: > 0 } own) return own;
        var heads = (ability.Applies ?? []).Where(r => r.Type == EntityType.Effect && effects.ContainsKey(r.Id))
            .Select(r => effects[r.Id].Name ?? "").Where(n => n.Contains(':')).Select(n => n.Substring(0, n.IndexOf(':')).Trim()).Distinct().ToList();
        return heads is [{ } head] ? head : $"Ability{ability.Id}";
    }

    private static List<TuningEntry> TuningsOf(AbilityDocument ability, string prefix) =>
        TuningNames.Entries(ability.Tuning, ValueOf)
            .Select(e => e with { NameKey = prefix + e.NameKey })
            .ToList();

    private static TuningLiteral? ValueOf(object? value)
    {
        if (value is not JsonElement element) return null;
        switch (element.ValueKind)
        {
            case JsonValueKind.Number:
                var raw = element.GetRawText();
                if (element.TryGetInt32(out var whole) && raw.IndexOfAny(['.', 'e', 'E']) < 0) return new TuningLiteral(CSharpTypes.Int, Int(whole), false);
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

    private static void AddNumber(List<Constant> fields, string name, double? value)
    {
        if (value is not { } number) return;
        var whole = number == Math.Floor(number) && Math.Abs(number) <= int.MaxValue;
        fields.Add(new Constant(name, whole ? CSharpTypes.Int : CSharpTypes.Double, whole ? Int((int)number) : Number(number)));
    }

    private static void AddCooldown(List<Constant> fields, string name, PhaseCooldown? cooldown)
    {
        if (cooldown is { Type: FixedValueTimer, Seconds: { } seconds }) AddNumber(fields, name, seconds);
    }

    private static void Write(SourceProductionContext context, Export export, ImmutableArray<Declared> declared)
    {
        var byClass = export.Records.ToLookup(r => r.ClassName);
        foreach (var declaredClass in declared.GroupBy(d => new ClassKey(d.Namespace, d.Name)).Select(g => g.First())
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
            foreach (var shared in record.SharedNames)
            {
                var parts = shared.Split('|');
                context.ReportDiagnostic(Diagnostic.Create(SharedEffectName, declaredClass.Location, record.Id, parts[1], parts[0] + EffectIdSuffix));
            }
            var members = new HashSet<string>(declaredClass.Members, StringComparer.Ordinal);
            var sharedTunings = new List<SharedTuningName>();
            var tunings = TuningNames.Of(record.Tunings, [], [], sharedTunings);
            TuningNames.Report(context, declaredClass.Location, declaredClass.Name, $"dungeon affix {record.Id}", sharedTunings, declaredClass.Fields, tunings);

            var source = new StringBuilder()
                .Append("// <auto-generated> by FellowshipSim.Codex.Generators from the game data")
                .Append(export.BuildDate != null ? $" of {export.BuildDate}" : "").Append(". </auto-generated>\n")
                .Append("#nullable enable\n")
                .Append("namespace ").Append(declaredClass.Namespace).Append(";\n\n")
                .Append("partial class ").Append(declaredClass.Name).Append("\n{\n");
            var first = true;
            foreach (var constant in record.Fields)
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
            var hasIcon = record.Fields.Any(f => f.Name == AffixIconName);
            var hasDescription = record.Fields.Any(f => f.Name == AffixDescriptionName);
            source.Append(first ? "" : "\n")
                .Append("    public override string? Icon => ").Append(hasIcon ? AffixIconName : "null").Append(";\n\n")
                .Append("    public override string Description => ").Append(hasDescription ? AffixDescriptionName : "\"\"").Append(";\n");
            first = false;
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
            source.Append("}\n");
            context.AddSource($"DungeonAffixes.{declaredClass.Name}.g.cs", SourceText.From(source.ToString(), Encoding.UTF8));
        }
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

    private static string Int(int value) => value.ToString(CultureInfo.InvariantCulture);

    private static string Literal(string value) => "\"" + value.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";

    private static string Number(double value) => value.ToString("R", CultureInfo.InvariantCulture);
}
