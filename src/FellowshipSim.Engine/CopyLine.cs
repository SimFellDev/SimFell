using System.Text.RegularExpressions;
using FellowshipSim.Core.Import;

namespace FellowshipSim.Engine;

public sealed partial record CopyLine(string Name, string? Source)
{
    public const string FormProblem = "a copy is " + SimProfile.Copy + "=<name> or " + SimProfile.Copy + "=<name>,<source>";

    private const string NameGroup = "name", SourceGroup = "source";

    [GeneratedRegex("""^(?<name>"[^"]+"|[^",]+?)\s*(?:,\s*(?<source>"[^"]+"|[^"]+))?$""")]
    private static partial Regex Form();

    public static CopyLine Parse(string value)
    {
        var form = Form().Match(value.Trim());
        var name = Unquoted(form.Groups[NameGroup]);
        var source = form.Groups[SourceGroup];
        if (name.Length == 0) throw new FormatException(FormProblem);
        return new CopyLine(name, source.Success ? Unquoted(source) : null);
    }

    public static CopyLinePlaces? PlacesOf(string line)
    {
        var valueAt = line.IndexOf('=') + 1;
        var value = line[valueAt..];
        var form = Form().Match(value.Trim());
        if (!form.Success) return null;
        LinePlace Place(Group part) => new(valueAt + value.Length - value.TrimStart().Length + part.Index, part.Length);
        var source = form.Groups[SourceGroup];
        return new CopyLinePlaces(Place(form.Groups[NameGroup]), source.Success ? Place(source) : null);
    }

    public static string Quoted(string name) => name.Contains(' ') || name.Contains(',') ? $"\"{name}\"" : name;

    public string Format() => $"{SimProfile.Copy}=\"{Name}\"{(Source == null ? "" : $",\"{Source}\"")}";

    private static string Unquoted(Group part) => part.Value.Trim('"').Trim();
}
