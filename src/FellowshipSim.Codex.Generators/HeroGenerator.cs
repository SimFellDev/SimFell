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
public sealed class HeroGenerator : IIncrementalGenerator
{
    private const string EntitiesName = "entities.jsonl";
    private const string SettingsName = "settings.json";
    private const string HeroesNamespace = "FellowshipSim.Core.Heroes.";
    private const string HeroType = "FellowshipSim.Core.Domain.Hero";
    private const string MainStatType = "global::FellowshipSim.Core.Domain.MainStat";
    private const string RoleType = "global::FellowshipSim.Core.Domain.Role";
    private const string HeroRecordType = "global::FellowshipSim.Core.Domain.GameHeroRecord";

    private static readonly DiagnosticDescriptor NoHero = new(
        "CODEX030", "A partial hero class names no hero record",
        "The partial class {0} names no hero record in the game data", "Codex", DiagnosticSeverity.Error, true);

    private static readonly DiagnosticDescriptor SeveralHeroes = new(
        "CODEX031", "A partial hero class names several hero records",
        "The partial class {0} names the hero records {1} in the game data", "Codex", DiagnosticSeverity.Error, true);

    private static readonly DiagnosticDescriptor DeclaredName = new(
        "CODEX033", "A hero constant's name is a member of the class",
        "The class {0} or a base class has a member {1}, and {1} is a constant of hero {2}; rename the member", "Codex", DiagnosticSeverity.Error, true);

    private sealed record Constant(string Name, string Type, string Literal);

    private sealed record Record(int Id, string Name, string ClassName, EquatableArray<Constant> Fields, EquatableArray<TuningEntry> Tunings,
        string MainStat, EquatableArray<string> TalentTree, EquatableArray<TableEntry> Weapons, string HeroRecord);

    private sealed record Export(EquatableArray<Record> Records, EquatableArray<HeroSegment> Segments, string? BuildDate);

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
        bool hero = false;
        var members = new HashSet<string>(StringComparer.Ordinal) { type.Name };
        for (var t = type; t != null; t = t.BaseType)
        {
            if (!SymbolEqualityComparer.Default.Equals(t, type) && t.ToDisplayString() == HeroType) hero = true;
            foreach (var member in t.GetMembers()) members.Add(member.Name);
        }
        if (!hero) return null;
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

        var heroes = new List<HeroDocument>();
        var slots = new List<TalentSlotDocument>();
        var powerAbilities = new Dictionary<int, int>();
        var weaponItems = new List<ItemDocument>();
        if (entities != null)
        {
            foreach (var line in entities.Lines)
            {
                ct.ThrowIfCancellationRequested();
                string text = line.ToString();
                if (!text.Contains("\"$type\":\"hero\"") && !text.Contains("\"$type\":\"talent-slot\"") && !text.Contains("\"$type\":\"weapon-power\"")
                    && !(text.Contains("\"$type\":\"item\"") && text.Contains("\"grants\":{\"type\":\"weapon-power\""))) continue;
                try
                {
                    switch (JsonSerializer.Deserialize<EntityDocument>(text, EntityDocuments.Options))
                    {
                        case HeroDocument h when (h.Name ?? "").Trim().Length > 0:
                            heroes.Add(h);
                            break;
                        case TalentSlotDocument s:
                            slots.Add(s);
                            break;
                        case WeaponPowerDocument p when p.Grants?.FirstOrDefault(g => g.Type == EntityType.Ability) is { } ability:
                            powerAbilities[p.Id] = ability.Id;
                            break;
                        case ItemDocument { Grants.Type: EntityType.WeaponPower, Hero: not null } i:
                            weaponItems.Add(i);
                            break;
                    }
                }
                catch (JsonException)
                {
                }
            }
        }

        var records = new List<Record>();
        foreach (var h in heroes.OrderBy(h => h.Id))
        {
            string name = h.Name!.Trim();
            var fields = FieldsOf(h);
            var tree = slots.Where(s => s.Hero.ToString() == h.Name).OrderBy(s => s.Row).ThenBy(s => s.Column)
                .Select(s => $"new({s.Row}, {s.Column}, {s.Cost}, {s.Talent.Id})");
            var weapons = weaponItems.Where(i => i.Hero.ToString() == h.Name && powerAbilities.ContainsKey(i.Grants!.Id))
                .Select(i => (Ability: powerAbilities[i.Grants!.Id], Name: i.Name ?? ""))
                .GroupBy(w => w.Ability).Select(g => g.First()).OrderBy(w => w.Ability)
                .Select(w => new TableEntry(w.Ability.ToString(CultureInfo.InvariantCulture), Literal(w.Name)));
            string mainStatLiteral = fields.FirstOrDefault(f => f.Name == "HeroMainStat")?.Literal ?? "";
            records.Add(new Record(h.Id, name, PascalCase(name), new([.. fields]), new([.. TuningsOf(h)]),
                mainStatLiteral, new([.. tree]), new([.. weapons]), HeroRecordLiteral(h, name, mainStatLiteral)));
        }
        return new Export(new([.. records]), HeroSegments.Of(entities, ct), buildDate);
    }

    private static List<Constant> FieldsOf(HeroDocument h)
    {
        var fields = new List<Constant>();
        AddString(fields, "Title", h.Title);
        if (h.MainStat is { } mainStat)
        {
            fields.Add(new Constant("HeroMainStat", MainStatType, MainStatType + "." + mainStat));
        }
        AddString(fields, "Color", h.Color);
        AddTexture(fields, "Portrait", h.Portrait);
        AddString(fields, "Role", h.Role);
        AddTexture(fields, "RoleIcon", h.RoleIcon);
        AddNumber(fields, "OverallDifficulty", h.OverallDifficulty);
        AddNumber(fields, "Offense", h.Offense);
        AddNumber(fields, "Defense", h.Defense);
        AddNumber(fields, "Control", h.Control);
        if (h.EnabledInGame is { } enabled) fields.Add(new Constant("HeroEnabledInGame", "bool", enabled ? "true" : "false"));
        foreach (var attribute in h.BaseAttributes ?? new Dictionary<string, double>())
        {
            string name = PascalCase(attribute.Key);
            if (name.Length == 0) continue;
            AddNumber(fields, name, attribute.Value);
        }
        return fields;
    }

    private static string HeroRecordLiteral(HeroDocument h, string name, string mainStat)
    {
        var attributes = h.BaseAttributes ?? new Dictionary<string, double>();
        string Attribute(string key) => Number(attributes.TryGetValue(key, out double v) ? v : 0.0);
        return $"new(Id: {h.Id}, Name: {Literal(name)}, Role: {RoleType}.{h.Role}, MainStat: {(mainStat.Length > 0 ? mainStat : "default")}, "
            + $"BaseHealth: {Attribute("BaseHealth")}, StaminaToMaxHealthMultiplier: {Attribute("StaminaToMaxHealthMultiplier")}, "
            + $"DodgeChance: {Attribute("DodgeChance")}, ParryChance: {Attribute("ParryChance")}, BlockChance: {Attribute("BlockChance")}, "
            + $"DamageThreatMultiplier: {Attribute("DamageThreatMultiplier")}, HealThreatMultiplier: {Attribute("HealThreatMultiplier")}, "
            + $"IncomingDamageMultiplier: {Attribute("IncomingDamageMultiplier")})";
    }

    private static void AddString(List<Constant> fields, string name, string? value)
    {
        if (value is not { Length: > 0 } v) return;
        fields.Add(new Constant("Hero" + name, "string", Literal(v)));
    }

    private static void AddTexture(List<Constant> fields, string name, string? texture)
    {
        if (texture is not { Length: > 0 } t) return;
        fields.Add(new Constant("Hero" + name, "string", Literal(Textures.Url(t))));
    }

    private static void AddNumber(List<Constant> fields, string name, double? value)
    {
        if (value is not { } v) return;
        bool whole = v == Math.Floor(v) && Math.Abs(v) <= int.MaxValue;
        fields.Add(new Constant("Hero" + name, whole ? "int" : "double",
            whole ? ((int)v).ToString(CultureInfo.InvariantCulture) : Number(v)));
    }

    private static List<TuningEntry> TuningsOf(HeroDocument hero)
    {
        var own = (hero.Tuning ?? new Dictionary<string, TuningReference>())
            .Where(t => t.Value.Owner is null || (t.Value.Owner.Type == EntityType.Hero && t.Value.Owner.Id == hero.Id));
        return TuningNames.Entries(own, v => ValueOf(v) is { } value ? (value.Type, value.Literal, false) : null);
    }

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
        var byClass = export.Records.ToLookup(r => r.ClassName);
        var matched = new HashSet<int>();
        foreach (var d in declared.GroupBy(d => (d.Namespace, d.Name)).Select(g => g.First())
                     .OrderBy(d => d.Namespace, StringComparer.Ordinal).ThenBy(d => d.Name, StringComparer.Ordinal))
        {
            var candidates = byClass[d.Name].ToList();
            if (candidates.Count == 0)
            {
                context.ReportDiagnostic(Diagnostic.Create(NoHero, d.Location, d.Name));
                continue;
            }
            if (candidates.Count != 1)
            {
                context.ReportDiagnostic(Diagnostic.Create(SeveralHeroes, d.Location, d.Name, string.Join(", ", candidates.Select(r => r.Id))));
                continue;
            }

            var record = candidates[0];
            matched.Add(record.Id);
            var members = new HashSet<string>(d.Members, StringComparer.Ordinal);
            var constants = new List<Constant>
            {
                new("HeroId", "int", record.Id.ToString(CultureInfo.InvariantCulture)),
                new("HeroName", "string", Literal(record.Name)),
            };
            constants.AddRange(record.Fields);
            var shared = new List<(string Name, string First, string Second)>();
            var tunings = TuningNames.Of(record.Tunings, export.Segments, [record.Name], shared);
            TuningNames.Report(context, d.Location, d.Name, $"hero {record.Id}", shared, d.Fields, tunings);

            var source = new StringBuilder()
                .Append("// <auto-generated> by FellowshipSim.Codex.Generators from the game data")
                .Append(export.BuildDate != null ? $" of {export.BuildDate}" : "").Append(". </auto-generated>\n")
                .Append("#nullable enable\n")
                .Append("namespace ").Append(d.Namespace).Append(";\n\n")
                .Append("partial class ").Append(d.Name).Append("\n{\n");
            bool first = true;
            foreach (var constant in constants)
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
            if (members.Contains("HeroTalentTree"))
            {
                context.ReportDiagnostic(Diagnostic.Create(DeclaredName, d.Location, d.Name, "HeroTalentTree", record.Id));
            }
            else
            {
                if (!first) source.Append('\n');
                first = false;
                source.Append("    public static readonly global::FellowshipSim.Core.Domain.TalentSlot[] HeroTalentTree =\n    [\n")
                    .Append(string.Concat(record.TalentTree.Select(s => "        " + s + ",\n"))).Append("    ];\n");
            }
            bool weapons = !members.Contains("HeroWeapons");
            if (!weapons)
            {
                context.ReportDiagnostic(Diagnostic.Create(DeclaredName, d.Location, d.Name, "HeroWeapons", record.Id));
            }
            else
            {
                if (!first) source.Append('\n');
                first = false;
                source.Append("    public static readonly global::System.Collections.Generic.IReadOnlyDictionary<int, string> HeroWeapons = ")
                    .Append(WeaponsLiteral(record, "    ")).Append(";\n");
            }
            bool heroRecord = !members.Contains("HeroRecord");
            if (!heroRecord)
            {
                context.ReportDiagnostic(Diagnostic.Create(DeclaredName, d.Location, d.Name, "HeroRecord", record.Id));
            }
            else
            {
                if (!first) source.Append('\n');
                first = false;
                source.Append("    public static readonly ").Append(HeroRecordType).Append(" HeroRecord = ").Append(record.HeroRecord).Append(";\n");
            }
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
            if (weapons) source.Append("\n    public override global::System.Collections.Generic.IReadOnlyDictionary<int, string> WeaponNames => HeroWeapons;\n");
            if (heroRecord) source.Append("\n    public override ").Append(HeroRecordType).Append(" Record => HeroRecord;\n");
            source.Append("}\n");
            context.AddSource($"Heroes.{d.Namespace.Substring(HeroesNamespace.Length)}.{d.Name}.g.cs", SourceText.From(source.ToString(), Encoding.UTF8));
        }

        var unmatched = export.Records.Where(r => !matched.Contains(r.Id)).OrderBy(r => r.Name, StringComparer.Ordinal).ToList();
        context.AddSource("GameHeroData.g.cs", SourceText.From(GameTables.Write("GameHeroData",
        [
            new GameTable("MainStats", "string", MainStatType, true,
                new([.. unmatched.Where(r => r.MainStat.Length > 0).Select(r => new TableEntry(Literal(r.Name), r.MainStat))])),
            new GameTable("TalentTrees", "string",
                "global::FellowshipSim.Core.Domain.TalentSlot[]", true,
                new([.. unmatched.Select(r => new TableEntry(Literal(r.Name),
                    "\n        [\n" + string.Concat(r.TalentTree.Select(s => "            " + s + ",\n")) + "        ]"))])),
            new GameTable("Weapons", "string",
                "global::System.Collections.Generic.IReadOnlyDictionary<int, string>", true,
                new([.. unmatched.Select(r => new TableEntry(Literal(r.Name), WeaponsLiteral(r, "        ")))])),
        ], export.BuildDate), Encoding.UTF8));

        var heroes = new StringBuilder()
            .Append("// <auto-generated> by FellowshipSim.Codex.Generators from the game data")
            .Append(export.BuildDate != null ? $" of {export.BuildDate}" : "").Append(". </auto-generated>\n")
            .Append("#nullable enable\n")
            .Append("namespace ").Append(GameTables.Namespace).Append(";\n\n")
            .Append("public static partial class GameHeroData\n{\n")
            .Append("    public static global::System.Collections.Generic.IReadOnlyList<").Append(HeroRecordType).Append("> Heroes { get; } =\n    [\n")
            .Append(string.Concat(export.Records.Select(r => "        " + r.HeroRecord + ",\n")))
            .Append("    ];\n}\n");
        context.AddSource("GameHeroData.Heroes.g.cs", SourceText.From(heroes.ToString(), Encoding.UTF8));
    }

    private static string WeaponsLiteral(Record record, string indent) =>
        "new global::System.Collections.Generic.Dictionary<int, string>\n" + indent + "{\n"
        + string.Concat(record.Weapons.Select(w => $"{indent}    [{w.Key}] = {w.Value},\n")) + indent + "}";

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
