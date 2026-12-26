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
public sealed class HeroGenerator : IIncrementalGenerator
{
    private const string HeroesNamespace = "FellowshipSim.Core.Heroes.";
    private const string HeroType = "FellowshipSim.Core.Domain.Hero";
    private const string MainStatType = "global::FellowshipSim.Core.Domain.MainStat";
    private const string RoleType = "global::FellowshipSim.Core.Domain.Role";
    private const string HeroRecordType = "global::FellowshipSim.Core.Domain.GameHeroRecord";
    private const string HeroMainStatName = "HeroMainStat";
    private const string HeroTalentTreeName = "HeroTalentTree";
    private const string HeroWeaponsName = "HeroWeapons";
    private const string HeroRecordName = "HeroRecord";
    private const string FieldPrefix = "Hero";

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

    private readonly record struct WeaponAbility(int Ability, string Name);

    private sealed record Record(int Id, string Name, string ClassName, EquatableArray<Constant> Fields, EquatableArray<TuningEntry> Tunings,
        string MainStat, EquatableArray<string> TalentTree, EquatableArray<TableEntry> Weapons, string HeroRecord);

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
        var hero = false;
        var members = new HashSet<string>(StringComparer.Ordinal) { type.Name };
        for (var t = type; t != null; t = t.BaseType)
        {
            if (!SymbolEqualityComparer.Default.Equals(t, type) && t.ToDisplayString() == HeroType) hero = true;
            foreach (var member in t.GetMembers()) members.Add(member.Name);
        }
        if (!hero) return null;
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

        var heroes = new List<HeroDocument>();
        var slots = new List<TalentSlotDocument>();
        var powerAbilities = new Dictionary<int, int>();
        var weaponItems = new List<ItemDocument>();
        if (entities != null)
        {
            foreach (var line in entities.Lines)
            {
                ct.ThrowIfCancellationRequested();
                var text = line.ToString();
                if (!text.Contains(HeroMarker) && !text.Contains(TalentSlotMarker) && !text.Contains(WeaponPowerMarker)
                    && !(text.Contains(ItemMarker) && text.Contains(WeaponPowerGrantMarker))) continue;
                try
                {
                    switch (JsonSerializer.Deserialize<EntityDocument>(text, EntityDocuments.Options))
                    {
                        case HeroDocument heroDocument when (heroDocument.Name ?? "").Trim().Length > 0:
                            heroes.Add(heroDocument);
                            break;
                        case TalentSlotDocument slotDocument:
                            slots.Add(slotDocument);
                            break;
                        case WeaponPowerDocument powerDocument when powerDocument.Grants?.FirstOrDefault(g => g.Type == EntityType.Ability) is { } ability:
                            powerAbilities[powerDocument.Id] = ability.Id;
                            break;
                        case ItemDocument { Grants.Type: EntityType.WeaponPower, Hero: not null } itemDocument:
                            weaponItems.Add(itemDocument);
                            break;
                    }
                }
                catch (JsonException)
                {
                }
            }
        }

        var records = new List<Record>();
        foreach (var heroDocument in heroes.OrderBy(h => h.Id))
        {
            var name = heroDocument.Name!.Trim();
            var fields = FieldsOf(heroDocument);
            var tree = slots.Where(s => s.Hero.ToString() == heroDocument.Name).OrderBy(s => s.Row).ThenBy(s => s.Column)
                .Select(s => $"new({s.Row}, {s.Column}, {s.Cost}, {s.Talent.Id})");
            var weapons = weaponItems.Where(i => i.Hero.ToString() == heroDocument.Name && powerAbilities.ContainsKey(i.Grants!.Id))
                .Select(i => new WeaponAbility(powerAbilities[i.Grants!.Id], i.Name ?? ""))
                .GroupBy(w => w.Ability).Select(g => g.First()).OrderBy(w => w.Ability)
                .Select(w => new TableEntry(w.Ability.ToString(CultureInfo.InvariantCulture), Literal(w.Name)));
            var mainStatLiteral = fields.FirstOrDefault(f => f.Name == HeroMainStatName)?.Literal ?? "";
            records.Add(new Record(heroDocument.Id, name, PascalCase(name), new([.. fields]), new([.. TuningsOf(heroDocument)]),
                mainStatLiteral, new([.. tree]), new([.. weapons]), HeroRecordLiteral(heroDocument, name, mainStatLiteral)));
        }
        return new Export(new([.. records]), HeroSegments.Of(entities, ct), buildDate);
    }

    private static List<Constant> FieldsOf(HeroDocument hero)
    {
        var fields = new List<Constant>();
        AddString(fields, "Title", hero.Title);
        if (hero.MainStat is { } mainStat)
        {
            fields.Add(new Constant(HeroMainStatName, MainStatType, MainStatType + "." + mainStat));
        }
        AddString(fields, "Color", hero.Color);
        AddTexture(fields, "Portrait", hero.Portrait);
        AddString(fields, "Role", hero.Role);
        AddTexture(fields, "RoleIcon", hero.RoleIcon);
        AddNumber(fields, "OverallDifficulty", hero.OverallDifficulty);
        AddNumber(fields, "Offense", hero.Offense);
        AddNumber(fields, "Defense", hero.Defense);
        AddNumber(fields, "Control", hero.Control);
        if (hero.EnabledInGame is { } enabled) fields.Add(new Constant(FieldPrefix + "EnabledInGame", CSharpTypes.Bool, enabled ? CSharpKeywords.True : CSharpKeywords.False));
        foreach (var attribute in hero.BaseAttributes ?? new Dictionary<string, double>())
        {
            var name = PascalCase(attribute.Key);
            if (name.Length == 0) continue;
            AddNumber(fields, name, attribute.Value);
        }
        return fields;
    }

    private static string HeroRecordLiteral(HeroDocument hero, string name, string mainStat)
    {
        var attributes = hero.BaseAttributes ?? new Dictionary<string, double>();
        string Attribute(string key) => Number(attributes.TryGetValue(key, out var value) ? value : 0.0);
        return $"new(Id: {hero.Id}, Name: {Literal(name)}, Role: {RoleType}.{hero.Role}, MainStat: {(mainStat.Length > 0 ? mainStat : "default")}, "
            + $"BaseHealth: {Attribute("BaseHealth")}, StaminaToMaxHealthMultiplier: {Attribute("StaminaToMaxHealthMultiplier")}, "
            + $"DodgeChance: {Attribute("DodgeChance")}, ParryChance: {Attribute("ParryChance")}, BlockChance: {Attribute("BlockChance")}, "
            + $"DamageThreatMultiplier: {Attribute("DamageThreatMultiplier")}, HealThreatMultiplier: {Attribute("HealThreatMultiplier")}, "
            + $"IncomingDamageMultiplier: {Attribute("IncomingDamageMultiplier")})";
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

    private static void AddNumber(List<Constant> fields, string name, double? value)
    {
        if (value is not { } number) return;
        var whole = number == Math.Floor(number) && Math.Abs(number) <= int.MaxValue;
        fields.Add(new Constant(FieldPrefix + name, whole ? CSharpTypes.Int : CSharpTypes.Double,
            whole ? ((int)number).ToString(CultureInfo.InvariantCulture) : Number(number)));
    }

    private static List<TuningEntry> TuningsOf(HeroDocument hero)
    {
        var own = (hero.Tuning ?? new Dictionary<string, TuningReference>())
            .Where(t => t.Value.Owner is null || (t.Value.Owner.Type == EntityType.Hero && t.Value.Owner.Id == hero.Id));
        return TuningNames.Entries(own, ValueOf);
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
            var candidates = byClass[declaredClass.Name].ToList();
            if (candidates.Count == 0)
            {
                context.ReportDiagnostic(Diagnostic.Create(NoHero, declaredClass.Location, declaredClass.Name));
                continue;
            }
            if (candidates.Count != 1)
            {
                context.ReportDiagnostic(Diagnostic.Create(SeveralHeroes, declaredClass.Location, declaredClass.Name, string.Join(", ", candidates.Select(r => r.Id))));
                continue;
            }

            var record = candidates[0];
            matched.Add(record.Id);
            var members = new HashSet<string>(declaredClass.Members, StringComparer.Ordinal);
            var constants = new List<Constant>
            {
                new("HeroId", CSharpTypes.Int, record.Id.ToString(CultureInfo.InvariantCulture)),
                new("HeroName", CSharpTypes.String, Literal(record.Name)),
            };
            constants.AddRange(record.Fields);
            var shared = new List<SharedTuningName>();
            var tunings = TuningNames.Of(record.Tunings, export.Segments, [record.Name], shared);
            TuningNames.Report(context, declaredClass.Location, declaredClass.Name, $"hero {record.Id}", shared, declaredClass.Fields, tunings);

            var source = new StringBuilder()
                .Append("// <auto-generated> by FellowshipSim.Codex.Generators from the game data")
                .Append(export.BuildDate != null ? $" of {export.BuildDate}" : "").Append(". </auto-generated>\n")
                .Append("#nullable enable\n")
                .Append("namespace ").Append(declaredClass.Namespace).Append(";\n\n")
                .Append("partial class ").Append(declaredClass.Name).Append("\n{\n");
            var first = true;
            foreach (var constant in constants)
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
            if (members.Contains(HeroTalentTreeName))
            {
                context.ReportDiagnostic(Diagnostic.Create(DeclaredName, declaredClass.Location, declaredClass.Name, HeroTalentTreeName, record.Id));
            }
            else
            {
                if (!first) source.Append('\n');
                first = false;
                source.Append("    public static readonly global::FellowshipSim.Core.Domain.TalentSlot[] HeroTalentTree =\n    [\n")
                    .Append(string.Concat(record.TalentTree.Select(s => "        " + s + ",\n"))).Append("    ];\n");
            }
            var weapons = !members.Contains(HeroWeaponsName);
            if (!weapons)
            {
                context.ReportDiagnostic(Diagnostic.Create(DeclaredName, declaredClass.Location, declaredClass.Name, HeroWeaponsName, record.Id));
            }
            else
            {
                if (!first) source.Append('\n');
                first = false;
                source.Append("    public static readonly global::System.Collections.Generic.IReadOnlyDictionary<int, string> HeroWeapons = ")
                    .Append(WeaponsLiteral(record, "    ")).Append(";\n");
            }
            var heroRecord = !members.Contains(HeroRecordName);
            if (!heroRecord)
            {
                context.ReportDiagnostic(Diagnostic.Create(DeclaredName, declaredClass.Location, declaredClass.Name, HeroRecordName, record.Id));
            }
            else
            {
                if (!first) source.Append('\n');
                first = false;
                source.Append("    public static readonly ").Append(HeroRecordType).Append(" HeroRecord = ").Append(record.HeroRecord).Append(";\n");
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
            if (weapons) source.Append("\n    public override global::System.Collections.Generic.IReadOnlyDictionary<int, string> WeaponNames => HeroWeapons;\n");
            if (heroRecord) source.Append("\n    public override ").Append(HeroRecordType).Append(" Record => HeroRecord;\n");
            source.Append("}\n");
            context.AddSource($"Heroes.{declaredClass.Namespace.Substring(HeroesNamespace.Length)}.{declaredClass.Name}.g.cs", SourceText.From(source.ToString(), Encoding.UTF8));
        }

        var unmatched = export.Records.Where(r => !matched.Contains(r.Id)).OrderBy(r => r.Name, StringComparer.Ordinal).ToList();
        context.AddSource("GameHeroData.g.cs", SourceText.From(GameTables.Write("GameHeroData",
        [
            new GameTable("MainStats", CSharpTypes.String, MainStatType, true,
                new([.. unmatched.Where(r => r.MainStat.Length > 0).Select(r => new TableEntry(Literal(r.Name), r.MainStat))])),
            new GameTable("TalentTrees", CSharpTypes.String,
                "global::FellowshipSim.Core.Domain.TalentSlot[]", true,
                new([.. unmatched.Select(r => new TableEntry(Literal(r.Name),
                    "\n        [\n" + string.Concat(r.TalentTree.Select(s => "            " + s + ",\n")) + "        ]"))])),
            new GameTable("Weapons", CSharpTypes.String,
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
