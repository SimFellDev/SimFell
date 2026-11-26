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

/// <summary>
/// Writes a <c>public partial class &lt;Name&gt;GameCreature</c> in <c>FellowshipSim.Core.Domain</c> for each creature of
/// the game data, deriving from <c>GameCreature</c>, with the game data's values as constants: <c>ID</c> (a
/// FellowshipLogs NPC actor's gameID), <c>NAME</c>, <c>RANK</c> (a <c>CreatureRank</c>, the SDK's ranks), <c>BASE_HEALTH</c>
/// (before the difficulty's scale), <c>SPIRIT_POINTS</c>, <c>KILL_SCORE</c> and the attributes <c>STRENGTH</c>, <c>AGILITY</c>,
/// <c>INTELLECT</c>, <c>ARMOR</c> and <c>RESIST</c>. <c>Abilities</c> has a <c>CreatureAbilitySlot</c> for each entry of the record's
/// <c>abilities[]</c> that names an ability (<see cref="CreatureAbilityText"/>), <c>Passives</c> the IDs of the effects of its
/// <c>passives</c>, <c>PassiveAbilities</c> the IDs of the abilities of its <c>passives</c> and <c>FoundIn</c> the IDs of the dungeons of its <c>foundIn</c>. The game data is the
/// AdditionalFiles <c>entities.jsonl</c> and <c>settings.json</c>, read through FellowshipAnalyzer.Codex.SDK. A class name is
/// from <see cref="CreatureClassNames"/>. <c>GameCreatures</c> has every class's values as a <c>CodexCreature</c>, by ID and by
/// name. A member of a hand-written <c>partial</c> of a creature class or of a base class with a generated member's name is
/// CODEX052; a value of the export that no member of the enums of <c>FellowshipSim.Core.Domain</c> names is a compile error in
/// the generated class, CODEX053 when the generator finds it first; a hit with no coefficient is CODEX054, a slot's phase with
/// no tag CODEX055 and an effect with several coefficients CODEX056.
/// </summary>
[Generator(LanguageNames.CSharp)]
public sealed class CreatureGenerator : IIncrementalGenerator
{
    private const string EntitiesName = "entities.jsonl";
    private const string SettingsName = "settings.json";
    private const string Namespace = "FellowshipSim.Core.Domain";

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

    /// <summary>One creature's values, as the generated class has them; the passives and slots are their source text.</summary>
    private sealed record Creature(int Id, string Name, string? Rank, double BaseHealth, int SpiritPoints, int KillScore,
        double Strength, double Agility, double Intellect, double Armor, double Resist, string Passives, string PassiveAbilities, string FoundIn, string Slots);

    /// <summary>The game data's creatures, the build date its settings name, and the problems reading it.</summary>
    private sealed record Export(EquatableArray<Creature> Creatures, string? BuildDate, EquatableArray<string> Problems);

    /// <summary>A partial class deriving from <c>GameCreature</c>: its name, the member names of the class and its base classes, and where it is declared.</summary>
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
                static (node, _) => node is ClassDeclarationSyntax c && c.Modifiers.Any(SyntaxKind.PartialKeyword) && c.Parent is FileScopedNamespaceDeclarationSyntax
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
        // The class's generated half is not in the compilation the generator reads, so the class names no base class here: a creature class is one named <Name>GameCreature.
        if (!type.Name.EndsWith("GameCreature", StringComparison.Ordinal)) return null;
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
        if (entities == null) problems.Add($"missing|{EntitiesName}");
        if (settings == null) problems.Add($"missing|{SettingsName}");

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
                string text = line.ToString();
                // Only creature, ability and effect lines are read in full.
                if (!text.StartsWith("{\"$type\":\"creature\"", StringComparison.Ordinal)
                    && !text.StartsWith("{\"$type\":\"ability\"", StringComparison.Ordinal)
                    && !text.StartsWith("{\"$type\":\"effect\"", StringComparison.Ordinal)) continue;
                try
                {
                    switch (JsonSerializer.Deserialize<EntityDocument>(text, EntityDocuments.Options))
                    {
                        case CreatureDocument c: documents.Add(c); break;
                        case AbilityDocument a: abilities[a.Id] = a; break;
                        case EffectDocument e: effects[e.Id] = e; break;
                    }
                }
                catch (JsonException e)
                {
                    problems.Add($"line|{line.LineNumber + 1}|{e.Message}");
                }
            }
        }

        var writer = new CreatureAbilityText(abilities, effects);
        var creatures = new List<Creature>();
        foreach (var c in documents.OrderBy(c => c.Id))
        {
            var slots = new StringBuilder();
            foreach (var entry in c.Abilities ?? [])
            {
                if (entry.Ability is { Type: EntityType.Ability }) slots.Append(writer.Slot(c, entry));
            }
            var passives = (c.Passives ?? []).Where(p => p.Ability is { Type: EntityType.Effect }).Select(p => p.Ability.Id).Distinct().ToList();
            var passiveAbilities = (c.Passives ?? []).Where(p => p.Ability is { Type: EntityType.Ability }).Select(p => p.Ability.Id).Distinct().ToList();
            creatures.Add(new Creature(c.Id, (c.Name ?? "").Trim(), c.Rank?.ToString(), c.Health ?? 0, c.SpiritPoints ?? 0, c.KillScore ?? 0,
                c.Strength ?? 0, c.Agility ?? 0, c.Intellect ?? 0, c.Armor ?? 0, c.Resist ?? 0,
                string.Join(", ", passives), string.Join(", ", passiveAbilities),
                string.Join(", ", (c.FoundIn ?? []).Where(d => d.Type == EntityType.Dungeon).Select(d => d.Id).Distinct()), slots.ToString()));
        }
        problems.AddRange(writer.Problems.Select(p => "problem|" + p));
        return new Export(new([.. creatures]), buildDate, new([.. problems]));
    }

    // The SDK's creature ranks, as an enum of the generated code's own: the generated code has no reference to the SDK.
    private static void WriteRanks(IncrementalGeneratorPostInitializationContext context)
    {
        var source = new StringBuilder()
            .Append("// <auto-generated> by FellowshipSim.Codex.Generators from FellowshipAnalyzer.Codex.SDK's CreatureRank. </auto-generated>\n")
            .Append("namespace ").Append(Namespace).Append(";\n\n")
            .Append("/// <summary>A creature's rank in the game data.</summary>\n")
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
        foreach (string problem in export.Problems)
        {
            var parts = problem.Split(['|'], 3);
            switch (parts[0])
            {
                case "missing":
                    context.ReportDiagnostic(Diagnostic.Create(MissingExport, Location.None, parts[1]));
                    break;
                case "line":
                    context.ReportDiagnostic(Diagnostic.Create(UnreadableLine, Location.None, EntitiesName, parts[1], parts[2]));
                    break;
                default:
                    // "problem|<code>|<message>"
                    var descriptor = parts[1] switch
                    {
                        CreatureAbilityText.UnknownValue => UnknownValue,
                        CreatureAbilityText.NoCoefficient => NoCoefficient,
                        CreatureAbilityText.NoPhaseTag => NoPhaseTag,
                        _ => SeveralCoefficients,
                    };
                    context.ReportDiagnostic(Diagnostic.Create(descriptor, Location.None, parts[2]));
                    break;
            }
        }

        var membersOf = declared.GroupBy(d => d.Name).ToDictionary(g => g.Key, g => g.First());
        var classNameOf = CreatureClassNames.Of(export.Creatures.Select(c => (c.Id, c.Name)));
        var classNames = new List<string>();
        foreach (var creature in export.Creatures)
        {
            string className = classNameOf[creature.Id];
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
                .Append("/// <summary>").Append(Escape(creature.Name.Length > 0 ? creature.Name : $"Creature {creature.Id}"))
                .Append(", creature ").Append(creature.Id).Append(" of the game data.</summary>\n")
                .Append("public partial class ").Append(className).Append(" : GameCreature\n{\n");
            bool first = true;
            void Member(string name, string text)
            {
                if (!Free(name)) return;
                if (!first) source.Append('\n');
                first = false;
                source.Append(text);
            }
            Member("ID", "    /// <summary>The creature's game ID: a FellowshipLogs NPC actor's gameID.</summary>\n"
                + $"    public const int ID = {creature.Id};\n");
            Member("NAME", $"    public const string NAME = {Literal(creature.Name)};\n");
            Member("RANK", "    /// <summary>The creature's rank; null for a creature the export has no rank for.</summary>\n"
                + $"    public static readonly CreatureRank? RANK = {(creature.Rank != null ? $"CreatureRank.{creature.Rank}" : "null")};\n");
            Member("BASE_HEALTH", "    /// <summary>The creature's health before the difficulty's scale.</summary>\n"
                + $"    public const double BASE_HEALTH = {Number(creature.BaseHealth)};\n");
            Member("SPIRIT_POINTS", "    /// <summary>The Spirit Points the creature is worth.</summary>\n"
                + $"    public const int SPIRIT_POINTS = {creature.SpiritPoints};\n");
            Member("KILL_SCORE", $"    public const int KILL_SCORE = {creature.KillScore};\n");
            Member("STRENGTH", "    /// <summary>Game data: <c>strength</c> of the creature record; 0 where the record has none.</summary>\n"
                + $"    public const double STRENGTH = {Number(creature.Strength)};\n");
            Member("AGILITY", "    /// <summary>Game data: <c>agility</c> of the creature record; 0 where the record has none.</summary>\n"
                + $"    public const double AGILITY = {Number(creature.Agility)};\n");
            Member("INTELLECT", "    /// <summary>Game data: <c>intellect</c> of the creature record; 0 where the record has none.</summary>\n"
                + $"    public const double INTELLECT = {Number(creature.Intellect)};\n");
            Member("ARMOR", "    /// <summary>Game data: <c>armor</c> of the creature record; 0 where the record has none.</summary>\n"
                + $"    public const double ARMOR = {Number(creature.Armor)};\n");
            Member("RESIST", "    /// <summary>Game data: <c>resist</c> of the creature record; 0 where the record has none.</summary>\n"
                + $"    public const double RESIST = {Number(creature.Resist)};\n");
            Member("Passives", "    /// <summary>Game data: the effect IDs of the creature record's <c>passives</c>.</summary>\n"
                + $"    public static IReadOnlyList<int> Passives {{ get; }} = [{creature.Passives}];\n");
            Member("PassiveAbilities", "    /// <summary>Game data: the ability IDs of the creature record's <c>passives</c>.</summary>\n"
                + $"    public static IReadOnlyList<int> PassiveAbilities {{ get; }} = [{creature.PassiveAbilities}];\n");
            Member("FoundIn", "    /// <summary>Game data: the dungeon IDs of the creature record's <c>foundIn</c>; empty for a creature of no dungeon.</summary>\n"
                + $"    public static IReadOnlyList<int> FoundIn {{ get; }} = [{creature.FoundIn}];\n");
            if (Free("Abilities") && Free("s_abilities"))
            {
                if (!first) source.Append('\n');
                first = false;
                source.Append("    /// <summary>Game data: a slot for each entry of the creature record's <c>abilities[]</c> that names an ability.</summary>\n")
                    .Append("    public static IReadOnlyList<CreatureAbilitySlot> Abilities => s_abilities.Value;\n\n")
                    .Append("    private static readonly Lazy<IReadOnlyList<CreatureAbilitySlot>> s_abilities = new(() =>\n    [\n")
                    .Append(creature.Slots)
                    .Append("    ]);\n");
            }
            source.Append("}\n");
            context.AddSource($"{className}.g.cs", SourceText.From(source.ToString(), Encoding.UTF8));
        }
        WriteLookup(context, classNames);
    }

    // GameCreatures: every creature class's values as a CodexCreature, by ID and by name.
    private static void WriteLookup(SourceProductionContext context, List<string> classNames)
    {
        var source = new StringBuilder()
            .Append("// <auto-generated> by FellowshipSim.Codex.Generators from the game data. </auto-generated>\n")
            .Append("#nullable enable\n")
            .Append("namespace ").Append(Namespace).Append(";\n\n")
            .Append("/// <summary>\n")
            .Append("/// One creature of the game data: the static values of its <c>&lt;Name&gt;GameCreature</c> class. <see cref=\"Abilities\"/> is\n")
            .Append("/// the class's slots, made on the first read.\n")
            .Append("/// </summary>\n")
            .Append("public sealed record CodexCreature(int Id, string Name, CreatureRank? Rank, double BaseHealth, int SpiritPoints, int KillScore,\n")
            .Append("    double Strength, double Agility, double Intellect, double Armor, double Resist, IReadOnlyList<int> Passives,\n")
            .Append("    IReadOnlyList<int> PassiveAbilities, IReadOnlyList<int> FoundIn, Func<IReadOnlyList<CreatureAbilitySlot>> AbilitySource)\n{\n")
            .Append("    public IReadOnlyList<CreatureAbilitySlot> Abilities => AbilitySource();\n}\n\n")
            .Append("/// <summary>Every creature of the game data.</summary>\n")
            .Append("public static partial class GameCreatures\n{\n")
            .Append("    /// <summary>Every creature, by ID.</summary>\n")
            .Append("    public static IReadOnlyList<CodexCreature> All { get; } =\n    [\n");
        foreach (string c in classNames)
        {
            source.Append("        new(").Append(c).Append(".ID, ").Append(c).Append(".NAME, ").Append(c).Append(".RANK, ")
                .Append(c).Append(".BASE_HEALTH, ").Append(c).Append(".SPIRIT_POINTS, ").Append(c).Append(".KILL_SCORE, ")
                .Append(c).Append(".STRENGTH, ").Append(c).Append(".AGILITY, ").Append(c).Append(".INTELLECT, ")
                .Append(c).Append(".ARMOR, ").Append(c).Append(".RESIST, ").Append(c).Append(".Passives, ")
                .Append(c).Append(".PassiveAbilities, ").Append(c).Append(".FoundIn, () => ").Append(c).Append(".Abilities),\n");
        }
        source.Append("    ];\n\n")
            .Append("    private static readonly Dictionary<int, CodexCreature> _byId = All.ToDictionary(c => c.Id);\n\n")
            .Append("    private static readonly Dictionary<string, CodexCreature[]> _byName = All.GroupBy(c => c.Name, StringComparer.OrdinalIgnoreCase)\n")
            .Append("        .ToDictionary(g => g.Key, g => g.ToArray(), StringComparer.OrdinalIgnoreCase);\n\n")
            .Append("    /// <summary>The creature with game ID <paramref name=\"id\"/> (a FellowshipLogs NPC actor's gameID); null when there is none.</summary>\n")
            .Append("    public static CodexCreature? ById(int id) => _byId.GetValueOrDefault(id);\n\n")
            .Append("    /// <summary>The one creature named <paramref name=\"name\"/>; null when none or several have the name.</summary>\n")
            .Append("    public static CodexCreature? ByName(string name) => Named(name) is [var one] ? one : null;\n\n")
            .Append("    /// <summary>Every creature named <paramref name=\"name\"/>, by ID.</summary>\n")
            .Append("    public static IReadOnlyList<CodexCreature> Named(string name) => _byName.GetValueOrDefault(name.Trim()) ?? [];\n")
            .Append("}\n");
        context.AddSource("GameCreatures.g.cs", SourceText.From(source.ToString(), Encoding.UTF8));
    }

    private static string Literal(string value) => "\"" + value.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";

    private static string Number(double value) => value.ToString("R", CultureInfo.InvariantCulture);

    private static string Escape(string value) => value.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;");
}
