using System.Collections.Immutable;
using System.Globalization;
using System.Reflection;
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
public sealed class GameSettingsGenerator : IIncrementalGenerator
{
    private const string DomainNamespace = "FellowshipSim.Core.Domain";
    private const string DungeonsNamespace = "FellowshipSim.Core.Dungeons";
    private const string DungeonLineStart = "{\"$type\":\"dungeon\"";
    private const string ImportNamespace = "FellowshipSim.Core.Import";
    private const string EternalLabelPrefix = "Eternal ";

    private static readonly DiagnosticDescriptor BadRow = new(
        "CODEX057", "A settings row has no member name",
        "{0}", "Codex", DiagnosticSeverity.Error, true);

    private static readonly DiagnosticDescriptor DeclaredName = new(
        "CODEX058", "A settings table member's name is a member of the class",
        "The class {0} or a base class has a member {1}, and {1} is a generated member of the table; rename the member", "Codex", DiagnosticSeverity.Error, true);

    private static readonly PresetFlag[] PresetFlags =
    [
        new("CanMiss", "Miss"),
        new("CanBeDodged", "Dodge"),
        new("CanBeParried", "Parry"),
        new("CanBeBlocked", "Block"),
        new("CanCrit", "Crit"),
        new("ApplyTargetArmor", "Armor"),
        new("ApplyTargetAvoidance", "Avoidance"),
        new("ApplyTargetAoeIncomingDamageMultiplier", "AoeMultiplier"),
        new("ApplySourceDifficultyMultipliers", "DifficultyMultipliers"),
        new("ApplyTargetIncomingDamageHealingMultipliers", "IncomingMultipliers"),
        new("ApplyTargetPhysicalDamageReduction", "PhysicalDamageReduction"),
        new("ApplyTargetPhysicalIncomingDamageMultiplier", "PhysicalIncomingDamageMultiplier"),
        new("ApplyTargetMagicDamageReduction", "MagicDamageReduction"),
        new("ApplyTargetMagicalIncomingDamageMultiplier", "MagicalIncomingDamageMultiplier"),
    ];

    private readonly record struct PresetFlag(string Flag, string Member);

    private sealed record Member(string Name, string Text);

    private sealed record Table(string Namespace, string Name, EquatableArray<Member> Members);

    private sealed record Declared(string Namespace, string Name, EquatableArray<string> Members, Location? Location)
    {
        public bool Equals(Declared? other) => other != null && Namespace == other.Namespace && Name == other.Name && Members.Equals(other.Members);

        public override int GetHashCode() => HashCode.Combine(Namespace, Name);
    }

    private sealed record Export(EquatableArray<Table> Tables, string? BuildDate, EquatableArray<string> Problems);

    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var export = context.AdditionalTextsProvider
            .Where(f => Path.GetFileName(f.Path) is ExportFiles.Entities or ExportFiles.Settings)
            .Collect()
            .Combine(GearKinds.Of(context.CompilationProvider))
            .Select((pair, ct) => Read(pair.Left, pair.Right, ct));
        var declared = context.SyntaxProvider.CreateSyntaxProvider(
                static (node, _) => node is ClassDeclarationSyntax declaration && declaration.Modifiers.Any(SyntaxKind.PartialKeyword) && declaration.Parent is FileScopedNamespaceDeclarationSyntax,
                static (ctx, ct) => DeclaredOf(ctx, ct))
            .Where(static d => d != null)
            .Collect();
        context.RegisterSourceOutput(export.Combine(declared), (spc, pair) => Write(spc, pair.Left, pair.Right!));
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
        return new Declared(type.ContainingNamespace.ToDisplayString(), type.Name, new([.. members.OrderBy(m => m, StringComparer.Ordinal)]), node.Identifier.GetLocation());
    }

    private static Export Read(ImmutableArray<AdditionalText> files, EquatableArray<string> kinds, CancellationToken ct)
    {
        var problems = new List<string>();
        var text = files.FirstOrDefault(f => Path.GetFileName(f.Path) == ExportFiles.Settings)?.GetText(ct);
        if (text == null) return new Export(new([]), null, new([]));
        var settings = JsonSerializer.Deserialize<SettingsFile>(text.ToString(), EntityDocuments.Options);
        if (settings == null) return new Export(new([]), null, new([]));
        var buildDate = settings.BuildDate?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

        var tables = new List<Table>();
        if (settings.EffectCalculationPresets is { } presets) tables.Add(Presets(presets, problems));
        if (settings.Threat is { } threat) tables.Add(Scalars(DomainNamespace, "ThreatSettings", threat));
        if (settings.AiGlobals is { } globals) tables.Add(Scalars(DomainNamespace, "AiGlobals", globals));
        if (settings.PartyScaling is { } party) tables.Add(PartyScalingTable(party, problems));
        if (settings.DungeonModifiers is { } modifiers) tables.Add(DungeonModifiers(modifiers, problems));
        if (settings.DifficultyScaling is { } difficulties) tables.Add(Difficulties(difficulties, problems));
        if (settings.RunRewards.Count > 0) tables.Add(RunRewardTable(settings, DungeonsOf(files, ct), kinds, problems));
        return new Export(new([.. tables]), buildDate, new([.. problems]));
    }

    private static List<DungeonDocument> DungeonsOf(ImmutableArray<AdditionalText> files, CancellationToken ct) =>
    [
        .. (files.FirstOrDefault(f => Path.GetFileName(f.Path) == ExportFiles.Entities)?.GetText(ct)?.Lines.Select(l => l.ToString()) ?? [])
            .Where(l => l.StartsWith(DungeonLineStart, StringComparison.Ordinal))
            .Select(l => JsonSerializer.Deserialize<EntityDocument>(l, EntityDocuments.Options)).OfType<DungeonDocument>(),
    ];

    private static Table RunRewardTable(SettingsFile settings, List<DungeonDocument> dungeons, EquatableArray<string> kinds, List<string> problems)
    {
        var kindList = kinds.ToList();
        var starts = new List<NamedLevel>();
        foreach (var (slot, level) in settings.Items.ItemTypeStartsDropAtItemLevel.Where(s => settings.StatCalculation.SlotWeights.ContainsKey(s.Key)))
        {
            if (GearKinds.OfSlot(kindList, slot) is { } kind) starts.Add(new NamedLevel(kind, level));
            else problems.Add($"Slot {slot} of itemTypeStartsDropAtItemLevel has no GearKind");
        }
        return new Table(ImportNamespace, "RunRewards", new([
            new Member("Tables", RunRewardText.Tables(settings, dungeons, problems)),
            new Member("DungeonLevelTypes", RunRewardText.DungeonLevelTypes(settings, dungeons)),
            new Member("EternalDifficulties", RunRewardText.EternalDifficulties(settings, dungeons)),
            new Member("StartItemLevels", RunRewardText.StartItemLevels(starts)),
        ]));
    }

    private static Table Presets(IReadOnlyDictionary<string, EffectCalculationPresetEntry> presets, List<string> problems)
    {
        var members = new List<Member>();
        var rows = new List<string>();
        var names = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var (row, preset) in presets)
        {
            var name = row.Replace("_", "");
            if (name.Length == 0 || !char.IsLetter(name[0]))
            {
                problems.Add($"Row {row} of effectCalculationPresets has no member name");
                continue;
            }
            if (names.TryGetValue(name, out var other))
            {
                problems.Add($"Rows {other} and {row} of effectCalculationPresets have the member name {name}");
                continue;
            }
            names[name] = row;
            var set = PresetFlags.Where(f => preset.Flags.TryGetValue(f.Flag, out var on) && on).Select(f => $"EffectCalculationFlags.{f.Member}").ToList();
            var flags = set.Count > 0 ? string.Join(" | ", set) : "EffectCalculationFlags.None";
            members.Add(new Member(name,
                $"    public static EffectCalculationPreset {name} {{ get; }} = new({Literal(row)}, {flags}, {Number(preset.DefaultSpread)});\n"));
            rows.Add(name);
        }
        members.Add(new Member("All",
            "    public static IReadOnlyList<EffectCalculationPreset> All { get; } =\n    [\n"
            + string.Concat(rows.Select(r => $"        {r},\n")) + "    ];\n"));
        members.Add(new Member("ByName",
            "    private static readonly Dictionary<string, EffectCalculationPreset> s_byName = All.ToDictionary(p => p.Name, StringComparer.Ordinal);\n\n"
            + "    public static EffectCalculationPreset? ByName(string name) => s_byName.GetValueOrDefault(name);\n"));
        return new Table(DomainNamespace, "EffectCalculationPresets", new([.. members]));
    }

    private static Table Scalars(string namespaceName, string className, object settings)
    {
        var members = new List<Member>();
        foreach (var property in settings.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            if (property.GetValue(settings) is not { } value || value is not (double or bool or int)) continue;
            var type = value is bool ? CSharpTypes.Bool : value is int ? CSharpTypes.Int : CSharpTypes.Double;
            var literal = value is bool flag ? (flag ? CSharpKeywords.True : CSharpKeywords.False) : value is int whole ? whole.ToString(CultureInfo.InvariantCulture) : Number((double)value);
            members.Add(new Member(property.Name, $"    public const {type} {property.Name} = {literal};\n"));
        }
        return new Table(namespaceName, className, new([.. members]));
    }

    private static Table PartyScalingTable(PartyScaling party, List<string> problems)
    {
        var members = Scalars(DomainNamespace, "PartyScaling", party).Members.ToList();
        const string prefix = "HolyTrinityNerf.";
        var names = new HashSet<string>(members.Select(m => m.Name), StringComparer.Ordinal);
        foreach (var (row, value) in party.HolyTrinityNerf ?? new Dictionary<string, double>())
        {
            var name = MemberName(row.StartsWith(prefix, StringComparison.Ordinal) ? row.Substring(prefix.Length) : row);
            if (name.Length == 0 || !char.IsLetter(name[0]) || !names.Add(name))
            {
                problems.Add($"Row {row} of partyScaling.holyTrinityNerf has no member name");
                continue;
            }
            members.Add(new Member(name, $"    public const double {name} = {Number(value)};\n"));
        }
        return new Table(DomainNamespace, "PartyScaling", new([.. members]));
    }

    private static Table DungeonModifiers(IReadOnlyDictionary<string, double> modifiers, List<string> problems)
    {
        var members = new List<Member>();
        var names = new HashSet<string>(StringComparer.Ordinal);
        foreach (var (row, value) in modifiers)
        {
            var name = MemberName(row);
            if (name.Length == 0 || !char.IsLetter(name[0]) || !names.Add(name))
            {
                problems.Add($"Row {row} of dungeonModifiers has no member name");
                continue;
            }
            members.Add(new Member(name, $"    public const double {name} = {Number(value)};\n"));
        }
        return new Table(DomainNamespace, "DungeonModifierScales", new([.. members]));
    }

    private static Table Difficulties(IReadOnlyDictionary<int, DifficultyLevel> difficulties, List<string> problems)
    {
        var levels = new StringBuilder();
        foreach (var (difficulty, level) in difficulties.OrderBy(d => d.Key))
        {
            var label = level.Label ?? "";
            int? eternal = label.StartsWith(EternalLabelPrefix, StringComparison.Ordinal)
                && int.TryParse(label.Substring(EternalLabelPrefix.Length), NumberStyles.None, CultureInfo.InvariantCulture, out var eternalNumber) ? eternalNumber : null;
            if (eternal == null)
            {
                problems.Add($"Difficulty {difficulty} of difficultyScaling has the label {label}, which is Eternal and a number alone");
                continue;
            }
            levels.Append($"        new({eternal}, {difficulty}, {Literal(label)}, {Number(level.Health)}, {Number(level.Damage)}),\n");
        }
        return new Table(DungeonsNamespace, "DifficultyScaling",
            new([new Member("Levels",
                "    public static readonly IReadOnlyList<DifficultyLevel> Levels =\n    [\n" + levels + "    ];\n")]));
    }

    private static string MemberName(string row)
    {
        var name = new StringBuilder();
        foreach (var character in row)
        {
            if (char.IsLetterOrDigit(character)) name.Append(character);
        }
        return name.ToString();
    }

    private static void Write(SourceProductionContext context, Export export, ImmutableArray<Declared> declared)
    {
        foreach (var problem in export.Problems) context.ReportDiagnostic(Diagnostic.Create(BadRow, Location.None, problem));
        var byClass = declared.GroupBy(d => new ClassKey(d.Namespace, d.Name)).ToDictionary(g => g.Key, g => g.First());
        foreach (var table in export.Tables)
        {
            var hand = byClass.GetValueOrDefault(new ClassKey(table.Namespace, table.Name));
            var source = new StringBuilder()
                .Append("// <auto-generated> by FellowshipSim.Codex.Generators from the game data")
                .Append(export.BuildDate != null ? $" of {export.BuildDate}" : "").Append(". </auto-generated>\n")
                .Append("#nullable enable\n")
                .Append("namespace ").Append(table.Namespace).Append(";\n\n")
                .Append("public static partial class ").Append(table.Name).Append("\n{\n");
            var first = true;
            foreach (var member in table.Members)
            {
                if (hand != null && hand.Members.Contains(member.Name))
                {
                    context.ReportDiagnostic(Diagnostic.Create(DeclaredName, hand.Location, table.Name, member.Name));
                    continue;
                }
                if (member.Text.Length == 0) continue;
                if (!first) source.Append('\n');
                first = false;
                source.Append(member.Text);
            }
            source.Append("}\n");
            context.AddSource($"{table.Name}.g.cs", SourceText.From(source.ToString(), Encoding.UTF8));
        }
    }

    private static string Literal(string value) => "\"" + value.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";

    private static string Number(double value) => value.ToString("R", CultureInfo.InvariantCulture);
}
