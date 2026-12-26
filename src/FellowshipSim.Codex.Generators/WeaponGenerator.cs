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
public sealed class WeaponGenerator : IIncrementalGenerator
{
    private const string CustomizationNamespace = "FellowshipSim.Core.Customization.";
    private const string WeaponNamespacePrefix = "FellowshipSim.Core.Customization.Weapon";
    private const string WeaponAbilitiesNamespace = "FellowshipSim.Core.Customization.WeaponAbilities";
    private const string WeaponType = "FellowshipSim.Core.Customization.Weapons.Weapon";
    private const string AbilityType = "FellowshipSim.Core.Domain.Ability";
    private const string AbilityEntityType = "Ability";
    private const string FieldPrefix = "Ability";
    private const string WeaponPowerAbilityIconName = "WeaponPowerAbilityIcon";

    private static readonly DiagnosticDescriptor NoRecord = new(
        "CODEX022", "A partial weapon or weapon ability class names no weapon power record",
        "The partial class {0} names no {1} in the game data", "Codex", DiagnosticSeverity.Error, true);

    private static readonly DiagnosticDescriptor SeveralRecords = new(
        "CODEX023", "A partial weapon or weapon ability class names several weapon power records",
        "The partial class {0} names the weapon power records {1} in the game data", "Codex", DiagnosticSeverity.Error, true);

    private static readonly DiagnosticDescriptor DeclaredName = new(
        "CODEX025", "A weapon constant's name is a member of the class",
        "The class {0} or a base class has a member {1}, and {1} is a constant of weapon power {2}; rename the member", "Codex", DiagnosticSeverity.Error, true);

    private sealed record Constant(string Name, string Type, string Literal, string? Field = null);

    private sealed record Item(int Id, string ClassName);

    private readonly record struct PowerItem(int PowerId, Item Item);

    private sealed record Power(int Id, string Name, string Icon, string ClassName, EquatableArray<Item> Items, int AbilityId, string AbilityName,
        string AbilityIcon, EquatableArray<Constant> AbilityFields, EquatableArray<TuningEntry> Tunings);

    private sealed record WeaponAbility(int Id, string Name, string Icon);

    private sealed record Export(EquatableArray<Power> Powers, EquatableArray<WeaponAbility> WeaponAbilities, EquatableArray<HeroSegment> Segments, string? BuildDate);

    private sealed record Declared(string Namespace, string Name, bool IsAbility, EquatableArray<string> Members, EquatableArray<string> Fields, DeclaredTuning Tuning, Location? Location)
    {
        public bool Equals(Declared? other) => other != null && Namespace == other.Namespace && Name == other.Name && IsAbility == other.IsAbility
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
                    && NamespaceOf(declaration) is { } namespaceName && namespaceName.StartsWith(WeaponNamespacePrefix, StringComparison.Ordinal),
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
        var namespaceName = NamespaceOf(node)!;
        var weapon = false;
        var ability = false;
        var members = new HashSet<string>(StringComparer.Ordinal) { type.Name };
        for (var t = type; t != null; t = t.BaseType)
        {
            var name = t.ToDisplayString();
            if (!SymbolEqualityComparer.Default.Equals(t, type))
            {
                if (name == WeaponType) weapon = true;
                if (name == AbilityType && namespaceName == WeaponAbilitiesNamespace) ability = true;
            }
            foreach (var member in t.GetMembers()) members.Add(member.Name);
        }
        if (!weapon && !ability) return null;
        return new Declared(namespaceName, type.Name, ability, new([.. members.OrderBy(m => m, StringComparer.Ordinal)]), new([.. TuningNames.FieldsOf(type)]), DeclaredTuning.Of(type),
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

        var powers = new List<WeaponPowerDocument>();
        var items = new List<PowerItem>();
        var abilities = new Dictionary<int, AbilityDocument>();
        var weaponAbilities = new List<AbilityDocument>();
        if (entities != null)
        {
            foreach (var line in entities.Lines)
            {
                ct.ThrowIfCancellationRequested();
                var text = line.ToString();
                var power = text.Contains(WeaponPowerMarker);
                var ability = text.Contains(AbilityMarker);
                var item = text.Contains(ItemMarker) && text.Contains(WeaponPowerGrantMarker);
                if (!power && !ability && !item) continue;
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
                    case WeaponPowerDocument powerDocument when (powerDocument.Name ?? "").Trim().Length > 0:
                        powers.Add(powerDocument);
                        break;
                    case AbilityDocument abilityDocument:
                        abilities[abilityDocument.Id] = abilityDocument;
                        if (abilityDocument.Category == AbilityCategory.Weapon) weaponAbilities.Add(abilityDocument);
                        break;
                    case ItemDocument { Grants: { } grants } itemDocument when (itemDocument.Name ?? "").Trim().Length > 0:
                        items.Add(new PowerItem(grants.Id, new Item(itemDocument.Id, PascalCase(itemDocument.Name!.Trim()))));
                        break;
                }
            }
        }

        var records = new List<Power>();
        foreach (var powerDocument in powers)
        {
            var name = powerDocument.Name!.Trim();
            var granted = (powerDocument.Grants ?? []).FirstOrDefault(g => g.Type.ToString() == AbilityEntityType && (g.Name ?? "").Trim() == name);
            var ability = granted != null ? abilities.GetValueOrDefault(granted.Id) : null;
            var powerItems = items.Where(i => i.PowerId == powerDocument.Id).Select(i => i.Item).OrderBy(i => i.Id).ToList();
            var fields = ability != null ? FieldsOf(ability) : [];
            var keys = ability != null ? FieldTuning.KeysOf(ability, fields.Select(f => f.Field).OfType<string>(), powerDocument) : [];
            var merged = new HashSet<string>(keys.Values.SelectMany(k => k), StringComparer.Ordinal);
            records.Add(new Power(powerDocument.Id, name, UrlOf(powerDocument.Icon), PascalCase(name), new([.. powerItems]), ability?.Id ?? 0, (ability?.Name ?? "").Trim(),
                UrlOf(ability?.Icon),
                new([.. fields]),
                new([.. TuningsOf(powerDocument).Where(t => !merged.Contains(t.Key))])));
        }
        var weapons = weaponAbilities.OrderBy(a => a.Id).Select(a => new WeaponAbility(a.Id, a.Name ?? "", UrlOf(a.Icon))).ToList();
        return new Export(new([.. records.OrderBy(r => r.Id)]), new([.. weapons]), HeroSegments.Of(entities, ct), buildDate);
    }

    private static string UrlOf(string? texture) => texture is { Length: > 0 } ? Textures.Url(texture) : "";

    private static List<Constant> FieldsOf(AbilityDocument ability)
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
        AddNumber(fields, "Duration", "duration", ability.Duration);
        AddNumber(fields, "Period", "period", ability.Period);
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

    private static List<TuningEntry> TuningsOf(WeaponPowerDocument power) =>
        TuningNames.Entries(power.Tuning, ValueOf);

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
        var withIcon = new HashSet<int>();
        var classes = declared.GroupBy(d => new ClassKey(d.Namespace, d.Name)).Select(g => g.First()).Where(d => !d.Tuning.IsHandWritten).ToList();
        var classNames = new HashSet<string>(classes.Select(d => d.Namespace + "." + d.Name), StringComparer.Ordinal);
        foreach (var declaredClass in classes
                     .OrderBy(d => d.Namespace, StringComparer.Ordinal).ThenBy(d => d.Name, StringComparer.Ordinal))
        {
            var candidates = export.Powers
                .Where(p => p.ClassName == declaredClass.Name || (!declaredClass.IsAbility && p.Items.Any(i => i.ClassName == declaredClass.Name)))
                .ToList();
            if (candidates.Count == 0)
            {
                context.ReportDiagnostic(Diagnostic.Create(NoRecord, declaredClass.Location, declaredClass.Name, declaredClass.IsAbility ? "weapon power record" : "weapon power record or weapon item"));
                continue;
            }
            if (candidates.Count != 1)
            {
                context.ReportDiagnostic(Diagnostic.Create(SeveralRecords, declaredClass.Location, declaredClass.Name, string.Join(", ", candidates.Select(p => p.Id))));
                continue;
            }

            var power = candidates[0];
            if (power.AbilityId == 0)
            {
                context.ReportDiagnostic(Diagnostic.Create(NoRecord, declaredClass.Location, declaredClass.Name, $"ability granted by weapon power {power.Id} under its name"));
                continue;
            }
            var owner = $"weapon power {power.Id}";
            var all = new List<Constant>
            {
                new("WeaponPowerId", CSharpTypes.Int, power.Id.ToString(CultureInfo.InvariantCulture)),
                new("WeaponPowerName", CSharpTypes.String, Literal(power.Name)),
            };
            if (power.Icon.Length > 0)
            {
                all.Add(new("WeaponPowerIcon", CSharpTypes.String, Literal(power.Icon)));
            }
            if (declaredClass.IsAbility)
            {
                all.Add(new("AbilityId", CSharpTypes.Int, power.AbilityId.ToString(CultureInfo.InvariantCulture)));
                all.Add(new("AbilityName", CSharpTypes.String, Literal(power.AbilityName)));
                all.AddRange(power.AbilityFields);
            }
            else
            {
                all.Add(new("WeaponPowerAbilityId", CSharpTypes.Int, power.AbilityId.ToString(CultureInfo.InvariantCulture)));
                if (power.AbilityIcon.Length > 0)
                {
                    all.Add(new(WeaponPowerAbilityIconName, CSharpTypes.String, Literal(power.AbilityIcon)));
                }
            }
            var shared = new List<SharedTuningName>();
            var tunings = declaredClass.IsAbility ? TuningNames.Of(power.Tunings, export.Segments, [], shared) : [];
            TuningNames.Report(context, declaredClass.Location, declaredClass.Name, owner, shared, declaredClass.Fields, tunings);

            var members = new HashSet<string>(declaredClass.Members, StringComparer.Ordinal);
            var source = new StringBuilder()
                .Append("// <auto-generated> by FellowshipSim.Codex.Generators from the game data")
                .Append(export.BuildDate != null ? $" of {export.BuildDate}" : "").Append(". </auto-generated>\n")
                .Append("#nullable enable\n")
                .Append("namespace ").Append(declaredClass.Namespace).Append(";\n\n")
                .Append("partial class ").Append(declaredClass.Name).Append("\n{\n");
            var first = true;
            var written = new HashSet<string>(StringComparer.Ordinal);
            foreach (var constant in all)
            {
                if (members.Contains(constant.Name))
                {
                    context.ReportDiagnostic(Diagnostic.Create(DeclaredName, declaredClass.Location, declaredClass.Name, constant.Name, power.Id));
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
                    context.ReportDiagnostic(Diagnostic.Create(DeclaredName, declaredClass.Location, declaredClass.Name, TuningNames.ConstantsName, power.Id));
                }
                else
                {
                    TuningNames.Write(source, tunings, false, !first);
                }
            }
            TuningNames.WriteTuned(context, source, DeclaredName, declaredClass.Location, declaredClass.Name, power.Id, declaredClass.Tuning,
                declaredClass.Tuning.Hides(classNames),
                all.Where(c => !members.Contains(c.Name) && !TuningNames.OverrideFieldNames.Contains(c.Name)).Select(c => new TuningField(c.Name, c.Type)),
                members.Contains(TuningNames.ConstantsName) ? [] : tunings);
            if (written.Contains(WeaponPowerAbilityIconName))
            {
                source.Append("\n    public override string? Icon => WeaponPowerAbilityIcon;\n");
                withIcon.Add(power.AbilityId);
            }
            source.Append("}\n");
            context.AddSource($"{declaredClass.Namespace.Substring(CustomizationNamespace.Length)}.{declaredClass.Name}.g.cs", SourceText.From(source.ToString(), Encoding.UTF8));
        }

        string Key(WeaponAbility weaponAbility) => weaponAbility.Id.ToString(CultureInfo.InvariantCulture);
        context.AddSource("GameIcons.g.cs", SourceText.From(GameTables.Write("GameIcons",
        [
            new GameTable("WeaponAbilities", CSharpTypes.Int, CSharpTypes.String, false,
                new([.. export.WeaponAbilities.Where(a => a.Icon.Length > 0 && !withIcon.Contains(a.Id)).Select(a => new TableEntry(Key(a), Literal(a.Icon)))])),
        ], export.BuildDate), Encoding.UTF8));
        context.AddSource("GameHeroData.g.cs", SourceText.From(GameTables.Write("GameHeroData",
        [
            new GameTable("WeaponAbilityNames", CSharpTypes.Int, CSharpTypes.String, false,
                new([.. export.WeaponAbilities.Select(a => new TableEntry(Key(a), Literal(a.Name)))])),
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
