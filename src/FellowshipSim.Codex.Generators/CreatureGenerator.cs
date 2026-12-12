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
public sealed class CreatureGenerator : IIncrementalGenerator
{
    private const string EntitiesName = "entities.jsonl";
    private const string SettingsName = "settings.json";
    private const string Namespace = "FellowshipSim.Core.Domain";
    private const string TargetTagsFileName = "CreatureTag.g.cs";
    private const string GameCreatureSuffix = "GameCreature";
    private const string MissingProblem = "missing";
    private const string LineProblem = "line";
    private const string ProblemKind = "problem";
    private const char ProblemSeparator = '|';
    private const int ProblemPartCount = 3;
    private const int MissingFilePart = 1;
    private const int LineNumberPart = 1;
    private const int LineMessagePart = 2;
    private const int ProblemCodePart = 1;
    private const int ProblemMessagePart = 2;

    private static readonly DiagnosticDescriptor MissingExport = new(
        "CODEX001", "The Codex export is missing",
        "The Codex export has no {0}: run tools/download-codex-export.sh", "Codex", DiagnosticSeverity.Error, true);

    private static readonly DiagnosticDescriptor UnreadableLine = new(
        "CODEX002", "A Codex export line does not read",
        "{0} line {1} does not read as an entity: {2}", "Codex", DiagnosticSeverity.Error, true);

    private static readonly DiagnosticDescriptor DeclaredName = new(
        "CODEX052", "A creature constant's name is a member of the class",
        "The class {0} or a base class has a member {1}, and {1} is a member of creature {2}'s generated class; rename the member", "Codex", DiagnosticSeverity.Error, true);

    private static readonly DiagnosticDescriptor UnknownValue = new(
        CreatureAbilityText.UnknownValue, "A creature ability value has no member in the enums of the domain",
        "{0}", "Codex", DiagnosticSeverity.Error, true);

    private static readonly DiagnosticDescriptor NoCoefficient = new(
        CreatureAbilityText.NoCoefficient, "A hit of a creature ability has no coefficient",
        "{0}", "Codex", DiagnosticSeverity.Warning, true);

    private static readonly DiagnosticDescriptor NoPhaseTag = new(
        CreatureAbilityText.NoPhaseTag, "A creature ability slot's phase has no tag",
        "{0}", "Codex", DiagnosticSeverity.Warning, true);

    private static readonly DiagnosticDescriptor SeveralCoefficients = new(
        CreatureAbilityText.SeveralCoefficients, "An effect of a creature ability has several coefficients",
        "{0}", "Codex", DiagnosticSeverity.Warning, true);

    private sealed record Creature(int Id, string Name, string? Rank, double BaseHealth, int SpiritPoints, int KillScore,
        double Strength, double Agility, double Intellect, double Armor, double Resist, string Passives, string PassiveAbilities, string FoundIn, string Slots);

    private sealed record Export(EquatableArray<Creature> Creatures, string? BuildDate, EquatableArray<string> Problems, EquatableArray<string> TargetTags);

    private sealed record Declared(string Name, EquatableArray<string> Members, Location? Location)
    {
        public bool Equals(Declared? other) => other != null && Name == other.Name && Members.Equals(other.Members);

        public override int GetHashCode() => Name.GetHashCode();
    }

    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        context.RegisterPostInitializationOutput(WriteRanks);
        var files = context.AdditionalTextsProvider
            .Where(f => Path.GetFileName(f.Path) is EntitiesName or SettingsName)
            .Collect();
        var export = files.Select((all, ct) => Read(all, ct));
        var declared = context.SyntaxProvider.CreateSyntaxProvider(
                static (node, _) => node is ClassDeclarationSyntax declaration && declaration.Modifiers.Any(SyntaxKind.PartialKeyword) && declaration.Parent is FileScopedNamespaceDeclarationSyntax
                    { Name: { } ns } && ns.ToString() == Namespace,
                static (ctx, ct) => DeclaredOf(ctx, ct))
            .Where(static d => d != null)
            .Collect();
        context.RegisterSourceOutput(export.Combine(declared), (spc, pair) => Write(spc, pair.Left, pair.Right!));
    }

    private static Declared? DeclaredOf(GeneratorSyntaxContext ctx, CancellationToken ct)
    {
        var node = (ClassDeclarationSyntax)ctx.Node;
        if (ctx.SemanticModel.GetDeclaredSymbol(node, ct) is not INamedTypeSymbol type) return null;
        if (!type.Name.EndsWith(GameCreatureSuffix, StringComparison.Ordinal)) return null;
        var members = new HashSet<string>(StringComparer.Ordinal) { type.Name };
        for (var t = type; t != null; t = t.BaseType)
        {
            foreach (var member in t.GetMembers()) members.Add(member.Name);
        }
        return new Declared(type.Name, new([.. members.OrderBy(m => m, StringComparer.Ordinal)]), node.Identifier.GetLocation());
    }

    private static Export Read(ImmutableArray<AdditionalText> files, CancellationToken ct)
    {
        var problems = new List<string>();
        var entities = files.FirstOrDefault(f => Path.GetFileName(f.Path) == EntitiesName)?.GetText(ct);
        var settings = files.FirstOrDefault(f => Path.GetFileName(f.Path) == SettingsName)?.GetText(ct);
        if (entities == null) problems.Add($"{MissingProblem}{ProblemSeparator}{EntitiesName}");
        if (settings == null) problems.Add($"{MissingProblem}{ProblemSeparator}{SettingsName}");

        string? buildDate = null;
        if (settings != null)
        {
            var file = JsonSerializer.Deserialize<SettingsFile>(settings.ToString(), EntityDocuments.Options);
            buildDate = file?.BuildDate?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        }

        var documents = new List<CreatureDocument>();
        var abilities = new Dictionary<int, AbilityDocument>();
        var effects = new Dictionary<int, EffectDocument>();
        if (entities != null)
        {
            foreach (var line in entities.Lines)
            {
                ct.ThrowIfCancellationRequested();
                var text = line.ToString();
                if (!text.StartsWith(CreatureLineStart, StringComparison.Ordinal)
                    && !text.StartsWith(AbilityLineStart, StringComparison.Ordinal)
                    && !text.StartsWith(EffectLineStart, StringComparison.Ordinal)) continue;
                try
                {
                    switch (JsonSerializer.Deserialize<EntityDocument>(text, EntityDocuments.Options))
                    {
                        case CreatureDocument creature: documents.Add(creature); break;
                        case AbilityDocument ability: abilities[ability.Id] = ability; break;
                        case EffectDocument effect: effects[effect.Id] = effect; break;
                    }
                }
                catch (JsonException exception)
                {
                    problems.Add($"{LineProblem}{ProblemSeparator}{line.LineNumber + 1}{ProblemSeparator}{exception.Message}");
                }
            }
        }

        var writer = new CreatureAbilityText(abilities, effects);
        var creatures = new List<Creature>();
        foreach (var creature in documents.OrderBy(c => c.Id))
        {
            var slots = new StringBuilder();
            foreach (var entry in creature.Abilities ?? [])
            {
                if (entry.Ability is { Type: EntityType.Ability }) slots.Append(writer.Slot(creature, entry));
            }
            var passives = (creature.Passives ?? []).Where(p => p.Ability is { Type: EntityType.Effect }).Select(p => p.Ability.Id).Distinct().ToList();
            var passiveAbilities = (creature.Passives ?? []).Where(p => p.Ability is { Type: EntityType.Ability }).Select(p => p.Ability.Id).Distinct().ToList();
            creatures.Add(new Creature(creature.Id, (creature.Name ?? "").Trim(), creature.Rank?.ToString(), creature.Health ?? 0, creature.SpiritPoints ?? 0, creature.KillScore ?? 0,
                creature.Strength ?? 0, creature.Agility ?? 0, creature.Intellect ?? 0, creature.Armor ?? 0, creature.Resist ?? 0,
                string.Join(", ", passives), string.Join(", ", passiveAbilities),
                string.Join(", ", (creature.FoundIn ?? []).Where(d => d.Type == EntityType.Dungeon).Select(d => d.Id).Distinct()), slots.ToString()));
        }
        problems.AddRange(writer.Problems.Select(p => ProblemKind + ProblemSeparator + p));
        return new Export(new([.. creatures]), buildDate, new([.. problems]), new([.. writer.TargetTagMembers]));
    }

    private static void WriteRanks(IncrementalGeneratorPostInitializationContext context)
    {
        var source = new StringBuilder()
            .Append("// <auto-generated> by FellowshipSim.Codex.Generators from FellowshipAnalyzer.Codex.SDK's CreatureRank. </auto-generated>\n")
            .Append("namespace ").Append(Namespace).Append(";\n\n")
            .Append("public enum CreatureRank\n{\n");
        foreach (var rank in Enum.GetValues<CreatureRank>())
        {
            source.Append("    ").Append(rank).Append(" = ").Append((int)rank).Append(",\n");
        }
        source.Append("}\n");
        context.AddSource("CreatureRank.g.cs", SourceText.From(source.ToString(), Encoding.UTF8));
    }

    private static void Write(SourceProductionContext context, Export export, ImmutableArray<Declared> declared)
    {
        foreach (var problem in export.Problems)
        {
            var parts = problem.Split([ProblemSeparator], ProblemPartCount);
            switch (parts[0])
            {
                case MissingProblem:
                    context.ReportDiagnostic(Diagnostic.Create(MissingExport, Location.None, parts[MissingFilePart]));
                    break;
                case LineProblem:
                    context.ReportDiagnostic(Diagnostic.Create(UnreadableLine, Location.None, EntitiesName, parts[LineNumberPart], parts[LineMessagePart]));
                    break;
                default:
                    var descriptor = parts[ProblemCodePart] switch
                    {
                        CreatureAbilityText.UnknownValue => UnknownValue,
                        CreatureAbilityText.NoCoefficient => NoCoefficient,
                        CreatureAbilityText.NoPhaseTag => NoPhaseTag,
                        _ => SeveralCoefficients,
                    };
                    context.ReportDiagnostic(Diagnostic.Create(descriptor, Location.None, parts[ProblemMessagePart]));
                    break;
            }
        }

        var membersOf = declared.GroupBy(d => d.Name).ToDictionary(g => g.Key, g => g.First());
        var classNameOf = CreatureClassNames.Of(export.Creatures.Select(c => new NamedCreature(c.Id, c.Name)));
        var classNames = new List<string>();
        foreach (var creature in export.Creatures)
        {
            var className = classNameOf[creature.Id];
            classNames.Add(className);
            var hand = membersOf.GetValueOrDefault(className);
            var taken = new HashSet<string>(hand?.Members ?? [], StringComparer.Ordinal);
            bool Free(string member)
            {
                if (!taken.Contains(member)) return true;
                context.ReportDiagnostic(Diagnostic.Create(DeclaredName, hand!.Location, className, member, creature.Id));
                return false;
            }
            var source = new StringBuilder()
                .Append("// <auto-generated> by FellowshipSim.Codex.Generators from the game data")
                .Append(export.BuildDate != null ? $" of {export.BuildDate}" : "").Append(". </auto-generated>\n")
                .Append("#nullable enable\n")
                .Append("namespace ").Append(Namespace).Append(";\n\n")
                .Append("public partial class ").Append(className).Append(" : GameCreature\n{\n");
            var first = true;
            void Member(string name, string text)
            {
                if (!Free(name)) return;
                if (!first) source.Append('\n');
                first = false;
                source.Append(text);
            }
            Member("ID", $"    public const int ID = {creature.Id};\n");
            Member("NAME", $"    public const string NAME = {Literal(creature.Name)};\n");
            Member("RANK", $"    public static readonly CreatureRank? RANK = {(creature.Rank != null ? $"CreatureRank.{creature.Rank}" : "null")};\n");
            Member("BASE_HEALTH", $"    public const double BASE_HEALTH = {Number(creature.BaseHealth)};\n");
            Member("SPIRIT_POINTS", $"    public const int SPIRIT_POINTS = {creature.SpiritPoints};\n");
            Member("KILL_SCORE", $"    public const int KILL_SCORE = {creature.KillScore};\n");
            Member("STRENGTH", $"    public const double STRENGTH = {Number(creature.Strength)};\n");
            Member("AGILITY", $"    public const double AGILITY = {Number(creature.Agility)};\n");
            Member("INTELLECT", $"    public const double INTELLECT = {Number(creature.Intellect)};\n");
            Member("ARMOR", $"    public const double ARMOR = {Number(creature.Armor)};\n");
            Member("RESIST", $"    public const double RESIST = {Number(creature.Resist)};\n");
            Member("Passives", $"    public static IReadOnlyList<int> Passives {{ get; }} = [{creature.Passives}];\n");
            Member("PassiveAbilities", $"    public static IReadOnlyList<int> PassiveAbilities {{ get; }} = [{creature.PassiveAbilities}];\n");
            Member("FoundIn", $"    public static IReadOnlyList<int> FoundIn {{ get; }} = [{creature.FoundIn}];\n");
            if (Free("Abilities") && Free("s_abilities"))
            {
                if (!first) source.Append('\n');
                first = false;
                source.Append("    public static IReadOnlyList<CreatureAbilitySlot> Abilities => s_abilities.Value;\n\n")
                    .Append("    private static readonly Lazy<IReadOnlyList<CreatureAbilitySlot>> s_abilities = new(() =>\n    [\n")
                    .Append(creature.Slots)
                    .Append("    ]);\n");
            }
            source.Append("}\n");
            context.AddSource($"{className}.g.cs", SourceText.From(source.ToString(), Encoding.UTF8));
        }
        WriteLookup(context, classNames);
        WriteTargetTags(context, export.TargetTags);
    }

    private static void WriteTargetTags(SourceProductionContext context, EquatableArray<string> members)
    {
        var source = new StringBuilder()
            .Append("// <auto-generated> by FellowshipSim.Codex.Generators from the game data's creature target tags. </auto-generated>\n")
            .Append("namespace ").Append(Namespace).Append(";\n\n")
            .Append("public enum CreatureTag\n{\n");
        foreach (var member in members) source.Append("    ").Append(member).Append(",\n");
        source.Append("}\n");
        context.AddSource(TargetTagsFileName, SourceText.From(source.ToString(), Encoding.UTF8));
    }

    private static void WriteLookup(SourceProductionContext context, List<string> classNames)
    {
        var source = new StringBuilder()
            .Append("// <auto-generated> by FellowshipSim.Codex.Generators from the game data. </auto-generated>\n")
            .Append("#nullable enable\n")
            .Append("namespace ").Append(Namespace).Append(";\n\n")
            .Append("public sealed record CodexCreature(int Id, string Name, CreatureRank? Rank, double BaseHealth, int SpiritPoints, int KillScore,\n")
            .Append("    double Strength, double Agility, double Intellect, double Armor, double Resist, IReadOnlyList<int> Passives,\n")
            .Append("    IReadOnlyList<int> PassiveAbilities, IReadOnlyList<int> FoundIn, Func<IReadOnlyList<CreatureAbilitySlot>> AbilitySource)\n{\n")
            .Append("    public IReadOnlyList<CreatureAbilitySlot> Abilities => AbilitySource();\n}\n\n")
            .Append("public static partial class GameCreatures\n{\n")
            .Append("    public static IReadOnlyList<CodexCreature> All { get; } =\n    [\n");
        foreach (var className in classNames)
        {
            source.Append("        new(").Append(className).Append(".ID, ").Append(className).Append(".NAME, ").Append(className).Append(".RANK, ")
                .Append(className).Append(".BASE_HEALTH, ").Append(className).Append(".SPIRIT_POINTS, ").Append(className).Append(".KILL_SCORE, ")
                .Append(className).Append(".STRENGTH, ").Append(className).Append(".AGILITY, ").Append(className).Append(".INTELLECT, ")
                .Append(className).Append(".ARMOR, ").Append(className).Append(".RESIST, ").Append(className).Append(".Passives, ")
                .Append(className).Append(".PassiveAbilities, ").Append(className).Append(".FoundIn, () => ").Append(className).Append(".Abilities),\n");
        }
        source.Append("    ];\n\n")
            .Append("    private static readonly Dictionary<int, CodexCreature> _byId = All.ToDictionary(c => c.Id);\n\n")
            .Append("    private static readonly Dictionary<string, CodexCreature[]> _byName = All.GroupBy(c => c.Name, StringComparer.OrdinalIgnoreCase)\n")
            .Append("        .ToDictionary(g => g.Key, g => g.ToArray(), StringComparer.OrdinalIgnoreCase);\n\n")
            .Append("    public static CodexCreature? ById(int id) => _byId.GetValueOrDefault(id);\n\n")
            .Append("    public static CodexCreature? ByName(string name) => Named(name) is [var one] ? one : null;\n\n")
            .Append("    public static IReadOnlyList<CodexCreature> Named(string name) => _byName.GetValueOrDefault(name.Trim()) ?? [];\n")
            .Append("}\n");
        context.AddSource("GameCreatures.g.cs", SourceText.From(source.ToString(), Encoding.UTF8));
    }

    private static string Literal(string value) => "\"" + value.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";

    private static string Number(double value) => value.ToString("R", CultureInfo.InvariantCulture);
}
