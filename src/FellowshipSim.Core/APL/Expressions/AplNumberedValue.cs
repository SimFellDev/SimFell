using System.Globalization;

namespace FellowshipSim.Core.APL.Expressions;

public sealed record AplNumberedValue(string Prefix, string Suffix, int Example, AplDoc Doc, Func<Hero, SimulationContext, int, double> Value)
{
    public const string Number = "<n>";

    public string Syntax => Prefix + Number + Suffix;

    public string Path(int number) => Prefix + number.ToString(CultureInfo.InvariantCulture) + Suffix;

    public string ExamplePath => Path(Example);

    public int? NumberOf(string path)
    {
        if (path.Length <= Prefix.Length + Suffix.Length || !path.StartsWith(Prefix, StringComparison.Ordinal)
            || !path.EndsWith(Suffix, StringComparison.Ordinal)) return null;
        var digits = path.AsSpan(Prefix.Length, path.Length - Prefix.Length - Suffix.Length);
        foreach (var digit in digits)
        {
            if (!char.IsAsciiDigit(digit)) return null;
        }
        return int.TryParse(digits, NumberStyles.None, CultureInfo.InvariantCulture, out var number) && number >= 1 ? number : null;
    }

    public AplDoc DocOf(int number)
    {
        var text = number.ToString(CultureInfo.InvariantCulture);
        return new AplDoc(Doc.Label.Replace(Number, text), Doc.Description.Replace(Number, text));
    }
}
