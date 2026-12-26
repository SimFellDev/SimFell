using System.Text;
using Fellowship.SDK.Models;
using FellowshipSim.Core.Overrides;
using Microsoft.CodeAnalysis;

namespace FellowshipSim.Codex.Generators;

internal static class TuningNames
{
    public const string ConstantsName = "Constants";

    public const string TuningName = "Tuning";

    public const string TunedName = "Tuned";

    public static readonly string[] TunedNames = [TuningName, TunedName];

    public static readonly string[] OverrideFieldNames = ["AbilityCooldown", "AbilityCharges", "AbilityCastTime"];

    private const string RecordTuningType = "global::FellowshipSim.Core.Overrides.RecordTuning";

    private const string ValuesByRankType = "global::System.Collections.Generic.IReadOnlyList<double>";

    private const string IdSuffix = "Id";

    public static readonly DiagnosticDescriptor SharedName = new(
        "CODEX038", "Two tuning keys of a record have one constant name",
        "The tuning keys {1} and {2} of {0} have different values and the one constant name {3}", "Codex", DiagnosticSeverity.Error, true);

    private readonly record struct OrderedTuningEntry(TuningEntry Entry, int Order);

    private readonly record struct TuningValueKey(string Last, string Type, string Literal, bool ByRank);

    private readonly record struct NamedTuningGroup(string Name, List<OrderedTuningEntry> Entries, int Order);

    public static readonly DiagnosticDescriptor DeclaredConstant = new(
        "CODEX039", "A hand-written constant has the name of a tuning constant",
        "The class {0} has a constant or static readonly field {1}, and Constants.{1} is a tuning value of {2}; delete or rename the field",
        "Codex", DiagnosticSeverity.Error, true);

    public static List<TuningEntry> Entries(IEnumerable<KeyValuePair<string, TuningReference>>? tuning,
        Func<object?, TuningLiteral?> valueOf)
    {
        var entries = new List<TuningEntry>();
        foreach (var reference in tuning ?? [])
        {
            if (reference.Key is not { Length: > 0 } key || valueOf(reference.Value.Value) is not { } value) continue;
            entries.Add(new TuningEntry(key, key, value.Type, value.Literal, value.ByRank));
        }
        return entries;
    }

    public static string Name(string key, IEnumerable<HeroSegment> segments, IReadOnlyCollection<string> ownHeroes) =>
        string.Concat(Segments(key, segments, ownHeroes).Select(PascalCase));

    private static List<string> Segments(string key, IEnumerable<HeroSegment> segments, IReadOnlyCollection<string> ownHeroes)
    {
        var parts = key.Split('.').ToList();
        if (parts.Count > 1 && segments.FirstOrDefault(s => s.Segment == parts[0]) is { } hero)
        {
            if (ownHeroes.Contains(hero.Hero)) parts.RemoveAt(0);
            else parts[0] = hero.Hero;
        }
        return parts;
    }

    private static List<List<OrderedTuningEntry>> Groups(List<OrderedTuningEntry> keys,
        IEnumerable<HeroSegment> segments, IReadOnlyCollection<string> ownHeroes)
    {
        var parts = keys.Select(k => Segments(k.Entry.NameKey, segments, ownHeroes)).ToList();
        bool Ends(int shorter, int longer) => parts[shorter].Count <= parts[longer].Count
            && parts[shorter].SequenceEqual(parts[longer].Skip(parts[longer].Count - parts[shorter].Count), StringComparer.Ordinal);

        var group = Enumerable.Range(0, keys.Count).ToArray();
        int Find(int index) => group[index] == index ? index : group[index] = Find(group[index]);
        for (var s = 0; s < keys.Count; s++)
        {
            var longer = Enumerable.Range(0, keys.Count).Where(l => l != s && Ends(s, l)).ToList();
            if (longer.Count == 0) continue;
            var chain = longer.Append(s).OrderBy(i => parts[i].Count).ToList();
            if (!chain.Zip(chain.Skip(1), (a, b) => Ends(a, b)).All(e => e)) continue;
            foreach (var longerIndex in longer) group[Find(longerIndex)] = Find(s);
        }
        return Enumerable.Range(0, keys.Count).GroupBy(Find).Select(g => g.Select(i => keys[i]).ToList()).ToList();
    }

    public static List<TuningConstant> Of(IEnumerable<TuningEntry> entries, IEnumerable<HeroSegment> segments, IReadOnlyCollection<string> ownHeroes,
        List<SharedTuningName> shared)
    {
        var all = entries.Select((e, i) => new OrderedTuningEntry(e, i)).ToList();
        var byValue = all
            .GroupBy(e => new TuningValueKey(e.Entry.NameKey.Split('.').Last(), e.Entry.Type, e.Entry.Literal, e.Entry.ByRank))
            .SelectMany(g => Groups(g.ToList(), segments, ownHeroes))
            .Select(g => g.OrderBy(e => e.Entry.NameKey.Length).ThenBy(e => e.Entry.NameKey, StringComparer.Ordinal).ToList())
            .Select(g => new NamedTuningGroup(Name(g[0].Entry.NameKey, segments, ownHeroes) + (g[0].Entry.ByRank ? "ByRank" : ""), g, g.Min(e => e.Order)))
            .OrderBy(g => g.Order)
            .ToList();
        var constants = new List<TuningConstant>();
        var named = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var (name, group, _) in byValue)
        {
            var first = group[0].Entry;
            var keys = string.Join(", ", group.Select(e => e.Entry.Key));
            if (named.TryGetValue(name, out var at))
            {
                var other = constants[at];
                if (other.Type == first.Type && other.Literal == first.Literal && other.ByRank == first.ByRank)
                {
                    constants[at] = other with { Keys = string.Join(", ", other.Keys.Split([", "], StringSplitOptions.None).Concat(group.Select(e => e.Entry.Key))
                        .OrderBy(k => k.Length).ThenBy(k => k, StringComparer.Ordinal)) };
                }
                else
                {
                    shared.Add(new SharedTuningName(name, other.Keys.Split([", "], StringSplitOptions.None)[0], first.Key));
                }
                continue;
            }
            named[name] = constants.Count;
            constants.Add(new TuningConstant(name, first.Type, first.Literal, first.ByRank, keys));
        }
        return constants;
    }

    public static void Report(SourceProductionContext context, Location? location, string className, string owner,
        IEnumerable<SharedTuningName> shared, IEnumerable<string> fields, IEnumerable<TuningConstant> constants)
    {
        foreach (var (name, namedKey, unnamedKey) in shared)
        {
            context.ReportDiagnostic(Diagnostic.Create(SharedName, location, owner, namedKey, unnamedKey, name));
        }
        var names = new HashSet<string>(constants.Select(c => c.Name), StringComparer.Ordinal);
        foreach (var field in fields.Where(names.Contains))
        {
            context.ReportDiagnostic(Diagnostic.Create(DeclaredConstant, location, className, field, owner));
        }
    }

    public static void Write(StringBuilder source, IEnumerable<TuningConstant> constants, bool hides, bool separate)
    {
        if (separate) source.Append('\n');
        source.Append("    public ").Append(hides ? "new " : "").Append("static class Constants\n    {\n");
        var first = true;
        foreach (var constant in constants)
        {
            if (!first) source.Append('\n');
            first = false;
            if (constant.ByRank)
            {
                source.Append("        public static readonly double[] ").Append(constant.Name).Append(" = [").Append(constant.Literal).Append("];\n");
            }
            else
            {
                source.Append("        public const ").Append(constant.Type).Append(' ').Append(constant.Name).Append(" = ").Append(constant.Literal).Append(";\n");
            }
        }
        source.Append("    }\n");
    }

    public static void WriteTuned(SourceProductionContext context, StringBuilder source, DiagnosticDescriptor declaredName, Location? location,
        string className, object owner, DeclaredTuning tuning, bool hides, IEnumerable<TuningField> fields, IEnumerable<TuningConstant> constants)
    {
        if (tuning.Conflict is { } conflict)
        {
            context.ReportDiagnostic(Diagnostic.Create(declaredName, location, className, conflict, owner));
            return;
        }
        var hiding = hides ? "new " : "";
        source.Append("\n    public ").Append(hiding).Append("sealed partial class Tuning : ").Append(RecordTuningType).Append("\n    {\n");
        foreach (var field in fields.Where(field => IsNumber(field.Type) && !field.Name.EndsWith(IdSuffix, StringComparison.Ordinal)))
        {
            WriteValue(source, TypeOf(field.Type, className, field.Name), field.Name, className);
        }
        foreach (var constant in constants)
        {
            if (constant.ByRank) WriteValue(source, ValuesByRankType, constant.Name, ConstantsName);
            else if (IsNumber(constant.Type)) WriteValue(source, TypeOf(constant.Type, className, constant.Name), constant.Name, ConstantsName);
        }
        source.Append("    }\n\n    public ").Append(hiding).Append("Tuning Tuned => field ??= Tunings.Of<Tuning>();\n");
    }

    private static bool IsNumber(string type) => type is CSharpTypes.Int or CSharpTypes.Double;

    private static string TypeOf(string constantType, string className, string name) => CountNames.IsCount(className, name) ? constantType : CSharpTypes.Double;

    private static void WriteValue(StringBuilder source, string type, string name, string owner) =>
        source.Append("        public ").Append(type).Append(' ').Append(name).Append(" { get; internal set; } = ").Append(owner).Append('.').Append(name).Append(";\n");

    public static IEnumerable<string> FieldsOf(INamedTypeSymbol type) =>
        type.GetMembers().OfType<IFieldSymbol>().Where(f => !f.IsImplicitlyDeclared && (f.IsConst || (f.IsStatic && f.IsReadOnly)))
            .Select(f => f.Name).Distinct().OrderBy(n => n, StringComparer.Ordinal);

    private static string PascalCase(string segment)
    {
        var result = new StringBuilder();
        var start = true;
        foreach (var character in segment)
        {
            if (char.IsLetterOrDigit(character))
            {
                result.Append(start ? char.ToUpperInvariant(character) : character);
                start = false;
            }
            else start = true;
        }
        return result.ToString();
    }
}
