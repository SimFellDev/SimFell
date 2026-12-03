using System.Text;
using Fellowship.SDK.Models;
using Microsoft.CodeAnalysis;

namespace FellowshipSim.Codex.Generators;

internal static class TuningNames
{
    public static readonly DiagnosticDescriptor SharedName = new(
        "CODEX038", "Two tuning keys of a record have one constant name",
        "The tuning keys {1} and {2} of {0} have different values and the one constant name {3}", "Codex", DiagnosticSeverity.Error, true);

    public static readonly DiagnosticDescriptor DeclaredConstant = new(
        "CODEX039", "A hand-written constant has the name of a tuning constant",
        "The class {0} has a constant or static readonly field {1}, and Constants.{1} is a tuning value of {2}; delete or rename the field",
        "Codex", DiagnosticSeverity.Error, true);

    public static List<TuningEntry> Entries(IEnumerable<KeyValuePair<string, TuningReference>>? tuning,
        Func<object?, (string Type, string Literal, bool ByRank)?> valueOf)
    {
        var entries = new List<TuningEntry>();
        foreach (var t in tuning ?? [])
        {
            if (t.Key is not { Length: > 0 } key || valueOf(t.Value.Value) is not { } value) continue;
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

    private static List<List<(TuningEntry Entry, int Order)>> Groups(List<(TuningEntry Entry, int Order)> keys,
        IEnumerable<HeroSegment> segments, IReadOnlyCollection<string> ownHeroes)
    {
        var parts = keys.Select(k => Segments(k.Entry.NameKey, segments, ownHeroes)).ToList();
        bool Ends(int shorter, int longer) => parts[shorter].Count <= parts[longer].Count
            && parts[shorter].SequenceEqual(parts[longer].Skip(parts[longer].Count - parts[shorter].Count), StringComparer.Ordinal);

        var group = Enumerable.Range(0, keys.Count).ToArray();
        int Find(int i) => group[i] == i ? i : group[i] = Find(group[i]);
        for (int s = 0; s < keys.Count; s++)
        {
            var longer = Enumerable.Range(0, keys.Count).Where(l => l != s && Ends(s, l)).ToList();
            if (longer.Count == 0) continue;
            var chain = longer.Append(s).OrderBy(i => parts[i].Count).ToList();
            if (!chain.Zip(chain.Skip(1), (a, b) => Ends(a, b)).All(e => e)) continue;
            foreach (int l in longer) group[Find(l)] = Find(s);
        }
        return Enumerable.Range(0, keys.Count).GroupBy(Find).Select(g => g.Select(i => keys[i]).ToList()).ToList();
    }

    public static List<TuningConstant> Of(IEnumerable<TuningEntry> entries, IEnumerable<HeroSegment> segments, IReadOnlyCollection<string> ownHeroes,
        List<(string Name, string First, string Second)> shared)
    {
        var all = entries.Select((e, i) => (Entry: e, Order: i)).ToList();
        var byValue = all
            .GroupBy(e => (Last: e.Entry.NameKey.Split('.').Last(), e.Entry.Type, e.Entry.Literal, e.Entry.ByRank))
            .SelectMany(g => Groups(g.ToList(), segments, ownHeroes))
            .Select(g => g.OrderBy(e => e.Entry.NameKey.Length).ThenBy(e => e.Entry.NameKey, StringComparer.Ordinal).ToList())
            .Select(g => (Name: Name(g[0].Entry.NameKey, segments, ownHeroes) + (g[0].Entry.ByRank ? "ByRank" : ""), Entries: g, Order: g.Min(e => e.Order)))
            .OrderBy(g => g.Order)
            .ToList();
        var constants = new List<TuningConstant>();
        var named = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var (name, group, _) in byValue)
        {
            var first = group[0].Entry;
            string keys = string.Join(", ", group.Select(e => e.Entry.Key));
            if (named.TryGetValue(name, out int at))
            {
                var other = constants[at];
                if (other.Type == first.Type && other.Literal == first.Literal && other.ByRank == first.ByRank)
                {
                    constants[at] = other with { Keys = string.Join(", ", other.Keys.Split([", "], StringSplitOptions.None).Concat(group.Select(e => e.Entry.Key))
                        .OrderBy(k => k.Length).ThenBy(k => k, StringComparer.Ordinal)) };
                }
                else
                {
                    shared.Add((name, other.Keys.Split([", "], StringSplitOptions.None)[0], first.Key));
                }
                continue;
            }
            named[name] = constants.Count;
            constants.Add(new TuningConstant(name, first.Type, first.Literal, first.ByRank, keys));
        }
        return constants;
    }

    public static void Report(SourceProductionContext context, Location? location, string className, string owner,
        IEnumerable<(string Name, string First, string Second)> shared, IEnumerable<string> fields, IEnumerable<TuningConstant> constants)
    {
        foreach (var (name, first, second) in shared)
        {
            context.ReportDiagnostic(Diagnostic.Create(SharedName, location, owner, first, second, name));
        }
        var names = new HashSet<string>(constants.Select(c => c.Name), StringComparer.Ordinal);
        foreach (string field in fields.Where(names.Contains))
        {
            context.ReportDiagnostic(Diagnostic.Create(DeclaredConstant, location, className, field, owner));
        }
    }

    public static void Write(StringBuilder source, IEnumerable<TuningConstant> constants, bool hides, bool separate)
    {
        if (separate) source.Append('\n');
        source.Append("    public ").Append(hides ? "new " : "").Append("static class Constants\n    {\n");
        bool first = true;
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

    public static IEnumerable<string> FieldsOf(INamedTypeSymbol type) =>
        type.GetMembers().OfType<IFieldSymbol>().Where(f => !f.IsImplicitlyDeclared && (f.IsConst || (f.IsStatic && f.IsReadOnly)))
            .Select(f => f.Name).Distinct().OrderBy(n => n, StringComparer.Ordinal);

    private static string PascalCase(string segment)
    {
        var result = new StringBuilder();
        bool start = true;
        foreach (char c in segment)
        {
            if (char.IsLetterOrDigit(c))
            {
                result.Append(start ? char.ToUpperInvariant(c) : c);
                start = false;
            }
            else start = true;
        }
        return result.ToString();
    }
}
