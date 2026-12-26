using System.Globalization;
using FellowshipSim.Core.APL;
using FellowshipSim.Core.Import;
using FellowshipSim.Core.Overrides;

namespace FellowshipSim.Engine;

public static class EngineOverrideLine
{
    public const char Separator = '.';

    public const string Prefix = SimProfile.Override + ".";

    public const string KeyProblem = "an override is " + Prefix + "<kind>.<record>.<value>=<number>";

    private const int KeyParts = 4;

    private const int KindPart = (int)OverridePart.Kind, RecordPart = (int)OverridePart.Record, ValuePart = (int)OverridePart.Value;

    public static IReadOnlyList<OverrideKind> Kinds { get; } = Enum.GetValues<OverrideKind>();

    public static IReadOnlyList<string> KindNames { get; } = [.. Kinds.Select(IncomingHitLine.WordOf)];

    public static string KindWords(OverrideKind kind) => AppliedOverride.ValueText(IncomingHitLine.WordOf(kind));

    public static string KindTitle(OverrideKind kind) => string.Concat(kind.ToString()[..1], KindWords(kind)[1..]);

    public static string Words(string typeName) =>
        string.Concat(typeName.Select((letter, at) => at > 0 && char.IsUpper(letter) ? $" {letter}" : letter.ToString()));

    public static bool IsKey(string key) => key.StartsWith(Prefix, StringComparison.Ordinal);

    public static OverrideKind? KindOf(string word) => KindNames.ToList().IndexOf(word) is >= 0 and var kindAt ? Kinds[kindAt] : null;

    public static bool NamesSameValue(string firstKey, string secondKey)
    {
        var first = firstKey.Split(Separator);
        var second = secondKey.Split(Separator);
        return first.Length == KeyParts && second.Length == KeyParts && first[KindPart] == second[KindPart] && first[ValuePart] == second[ValuePart]
            && AplNames.SameName(first[RecordPart], second[RecordPart]);
    }

    public static string Key(EngineOverride entry) =>
        string.Join(Separator, SimProfile.Override, IncomingHitLine.WordOf(entry.Kind), entry.Record, entry.Value);

    public static string Format(EngineOverride entry) => $"{Key(entry)}={AbilityFields.Text(entry.Amount)}";

    public static EngineOverride Parse(string line) => Read(line, out var problem) ?? throw new FormatException(problem!.Text);

    public static EngineOverride? Read(string line, out OverrideProblem? problem)
    {
        problem = null;
        var parts = KeyOf(line).Split(Separator);
        if (!line.Contains('=') || parts.Length != KeyParts || parts[0] != SimProfile.Override) problem = new OverrideProblem(OverridePart.Key, KeyProblem);
        else if (KindOf(parts[KindPart]) is not { } kind) problem = new OverrideProblem(OverridePart.Kind, $"'{parts[KindPart]}' is no kind of override ({string.Join(", ", KindNames)})");
        else if (Number(line) is not { } number) problem = new OverrideProblem(OverridePart.Number, $"'{TextOf(line, OverridePart.Number)}' is not a number");
        else return new EngineOverride(kind, parts[RecordPart], parts[ValuePart], number);
        return null;
    }

    public static LinePlace PlaceOf(string line, OverridePart part)
    {
        var key = KeyOf(line);
        if (part == OverridePart.Key) return new LinePlace(0, key.Length);
        if (part == OverridePart.Number)
        {
            var valueAt = line.IndexOf('=') + 1;
            var value = line[valueAt..];
            return new LinePlace(valueAt + value.Length - value.TrimStart().Length, value.Trim().Length);
        }
        var parts = key.Split(Separator);
        return new LinePlace(parts.Take((int)part).Sum(above => above.Length + 1), parts[(int)part].Length);
    }

    private static string TextOf(string line, OverridePart part)
    {
        var place = PlaceOf(line, part);
        return line.Substring(place.Start, place.Length);
    }

    private static string KeyOf(string line) => (line.IndexOf('=') is >= 0 and var assignAt ? line[..assignAt] : line).TrimEnd();

    private static double? Number(string line) =>
        double.TryParse(TextOf(line, OverridePart.Number), NumberStyles.Float, CultureInfo.InvariantCulture, out var number) && double.IsFinite(number) ? number : null;
}
