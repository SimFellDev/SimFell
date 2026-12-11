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
public sealed class DungeonAffixGenerator : IIncrementalGenerator
{
    private const string EntitiesName = "entities.jsonl";
    private const string SettingsName = "settings.json";
    private const string AffixType = "FellowshipSim.Core.Dungeons.Affixes.DungeonAffix";
    private const string AffixNamespace = "FellowshipSim.Core.Dungeons.Affixes";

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
                    && NamespaceOf(c) is { } ns && ns.StartsWith(AffixNamespace, StringComparison.Ordinal),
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
        bool affix = false;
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
        var entities = files.FirstOrDefault(f => Path.GetFileName(f.Path) == EntitiesName)?.GetText(ct);
        var settings = files.FirstOrDefault(f => Path.GetFileName(f.Path) == SettingsName)?.GetText(ct);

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
                string text = line.ToString();
                if (!text.StartsWith("{\"$type\":\"dungeon-affix\"", StringComparison.Ordinal)
                    && !text.StartsWith("{\"$type\":\"ability\"", StringComparison.Ordinal)
                    && !text.StartsWith("{\"$type\":\"effect\"", StringComparison.Ordinal)
                    && !text.StartsWith("{\"$type\":\"creature\"", StringComparison.Ordinal)) continue;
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
                    case DungeonAffixDocument a when (a.Name ?? "").Trim().Length > 0: affixes.Add(a); break;
                    case AbilityDocument b: abilities[b.Id] = b; break;
                    case EffectDocument e: effects[e.Id] = e; break;
                    case CreatureDocument c: creatures.Add(c); break;
                }
            }
        }

        var records = new List<Record>();
        foreach (var affix in affixes.OrderBy(a => a.Id))
        {
            string name = affix.Name!.Trim();
            var fields = new List<Constant>
            {
                new("AffixId", "int", Int(affix.Id)),
                new("AffixName", "string", Literal(name)),
            };
            if (affix.Icon is { Length: > 0 } icon)
            {
                fields.Add(new("AffixIcon", "string", Literal(Textures.Url(icon))));
            }
            if (affix.Description is { Length: > 0 } description)
            {
                string untagged = System.Text.RegularExpressions.Regex.Replace(WithPlaceholders(description, affix.Placeholders), "<[^>]*>", "").Replace("\r\n", "\n").Trim();
                fields.Add(new("AffixDescription", "string", Literal(untagged).Replace("\n", "\\n")));
            }
            var tunings = new List<TuningEntry>();
            var effectIds = new List<int>();
            void AddEffects(IEnumerable<EntityReference>? references)
            {
                foreach (var r in references ?? [])
                {
                    if (r.Type == EntityType.Effect && !effectIds.Contains(r.Id)) effectIds.Add(r.Id);
                }
            }
            AddEffects(affix.Applies);

            var granted = (affix.Grants ?? []).Where(g => g.Type == EntityType.Ability).ToList();
            if (granted is [{ } grant] && abilities.TryGetValue(grant.Id, out var ability))
            {
                fields.Add(new("AffixAbilityId", "int", Int(ability.Id)));
                AddEffects(ability.Applies);
                AddEffects(ability.Parts);
                tunings.AddRange(TuningsOf(ability, ""));
            }

            var applied = new HashSet<int>((affix.Applies ?? []).Where(r => r.Type == EntityType.Effect).Select(r => r.Id));
            foreach (var creature in creatures.Where(c => (c.Passives ?? []).Any(p => p.Ability is { Type: EntityType.Effect } e && applied.Contains(e.Id))).OrderBy(c => c.Id))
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
                    string abilityName = AbilityName(creatureAbility, effects);
                    tunings.AddRange(TuningsOf(creatureAbility, abilityName + "."));
                    if (!(creature.Abilities ?? []).Contains(entry)) continue;
                    string prefix = PascalCase(abilityName);
                    fields.Add(new(prefix + "AbilityId", "int", Int(creatureAbility.Id)));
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
                string prefix = group.Key;
                fields.Add(new(prefix + "EffectId", "int", Int(effect.Id)));
                if (effect.Infinite != true) AddNumber(fields, prefix + "Duration", effect.Duration);
                if (effect.MaxStacks is { } stacks) fields.Add(new(prefix + "MaxStacks", "int", Int(stacks)));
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
        string Percent(double share) => Number(Math.Round(share * 100, 4)) + "%";
        if (placeholder.Format == "reduction") return Percent(1 - value);
        if (placeholder.Percent == true) return Percent(placeholder.Multiplies == true ? value - 1 : value);
        return placeholder.Unit == "seconds" ? Number(value) + " seconds" : Number(value);
    }

    private static string AbilityName(AbilityDocument ability, Dictionary<int, EffectDocument> effects)
    {
        if ((ability.Name ?? "").Trim() is { Length: > 0 } own) return own;
        var heads = (ability.Applies ?? []).Where(r => r.Type == EntityType.Effect && effects.ContainsKey(r.Id))
            .Select(r => effects[r.Id].Name ?? "").Where(n => n.Contains(':')).Select(n => n.Substring(0, n.IndexOf(':')).Trim()).Distinct().ToList();
        return heads is [{ } head] ? head : $"Ability{ability.Id}";
    }

    private static List<TuningEntry> TuningsOf(AbilityDocument ability, string prefix) =>
        TuningNames.Entries(ability.Tuning, v => ValueOf(v) is { } value ? (value.Type, value.Literal, false) : null)
            .Select(e => e with { NameKey = prefix + e.NameKey })
            .ToList();

    private static (string Type, string Literal)? ValueOf(object? value)
    {
        if (value is not JsonElement element) return null;
        switch (element.ValueKind)
        {
            case JsonValueKind.Number:
                string raw = element.GetRawText();
                if (element.TryGetInt32(out int whole) && raw.IndexOfAny(['.', 'e', 'E']) < 0) return ("int", Int(whole));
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

    private static void AddNumber(List<Constant> fields, string name, double? value)
    {
        if (value is not { } v) return;
        bool whole = v == Math.Floor(v) && Math.Abs(v) <= int.MaxValue;
        fields.Add(new Constant(name, whole ? "int" : "double", whole ? Int((int)v) : Number(v)));
    }

    private static void AddCooldown(List<Constant> fields, string name, PhaseCooldown? cooldown)
    {
        if (cooldown is { Type: "FixedValue", Seconds: { } seconds }) AddNumber(fields, name, seconds);
    }

    private static void Write(SourceProductionContext context, Export export, ImmutableArray<Declared> declared)
    {
        var byClass = export.Records.ToLookup(r => r.ClassName);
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
            foreach (string shared in record.SharedNames)
            {
                var parts = shared.Split('|');
                context.ReportDiagnostic(Diagnostic.Create(SharedEffectName, d.Location, record.Id, parts[1], parts[0] + "EffectId"));
            }
            var members = new HashSet<string>(d.Members, StringComparer.Ordinal);
            var sharedTunings = new List<(string Name, string First, string Second)>();
            var tunings = TuningNames.Of(record.Tunings, [], [], sharedTunings);
            TuningNames.Report(context, d.Location, d.Name, $"dungeon affix {record.Id}", sharedTunings, d.Fields, tunings);

            var source = new StringBuilder()
                .Append("// <auto-generated> by FellowshipSim.Codex.Generators from the game data")
                .Append(export.BuildDate != null ? $" of {export.BuildDate}" : "").Append(". </auto-generated>\n")
                .Append("#nullable enable\n")
                .Append("namespace ").Append(d.Namespace).Append(";\n\n")
                .Append("partial class ").Append(d.Name).Append("\n{\n");
            bool first = true;
            foreach (var constant in record.Fields)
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
            bool hasIcon = record.Fields.Any(f => f.Name == "AffixIcon"), hasDescription = record.Fields.Any(f => f.Name == "AffixDescription");
            source.Append(first ? "" : "\n")
                .Append("    public override string? Icon => ").Append(hasIcon ? "AffixIcon" : "null").Append(";\n\n")
                .Append("    public override string Description => ").Append(hasDescription ? "AffixDescription" : "\"\"").Append(";\n");
            first = false;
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
            context.AddSource($"DungeonAffixes.{d.Name}.g.cs", SourceText.From(source.ToString(), Encoding.UTF8));
        }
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

    private static string Int(int value) => value.ToString(CultureInfo.InvariantCulture);

    private static string Literal(string value) => "\"" + value.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";

    private static string Number(double value) => value.ToString("R", CultureInfo.InvariantCulture);
}
