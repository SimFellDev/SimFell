using System.Globalization;

namespace FellowshipSim.Core.APL.Expressions;

/// <summary>
/// A value whose path holds a whole number n between <see cref="Prefix"/> and <see cref="Suffix"/>
/// (<c>incoming_damage_5s</c>, <c>party.below.50</c>), in <see cref="PropertyExpression.Numbered"/>. Its doc's label and
/// meaning have <see cref="Number"/> where n goes. <see cref="Example"/> is the n of the path the editor offers.
/// </summary>
public sealed record AplNumberedValue(string Prefix, string Suffix, int Example, AplDoc Doc, Func<Hero, SimulationContext, int, double> Value)
{
    /// <summary>The place of n in <see cref="Doc"/>'s label and meaning.</summary>
    public const string Number = "<n>";

    /// <summary>The path as the condition reference writes it: n as <see cref="Number"/>.</summary>
    public string Syntax => Prefix + Number + Suffix;

    /// <summary>The path with n.</summary>
    public string Path(int n) => Prefix + n.ToString(CultureInfo.InvariantCulture) + Suffix;

    /// <summary>The path with <see cref="Example"/>.</summary>
    public string ExamplePath => Path(Example);

    /// <summary>The n of <paramref name="path"/> (lower case): a whole number of 1 or more written in digits alone; null for a path of another form.</summary>
    public int? NumberOf(string path)
    {
        if (path.Length <= Prefix.Length + Suffix.Length || !path.StartsWith(Prefix, StringComparison.Ordinal)
            || !path.EndsWith(Suffix, StringComparison.Ordinal)) return null;
        var digits = path.AsSpan(Prefix.Length, path.Length - Prefix.Length - Suffix.Length);
        foreach (char c in digits)
        {
            if (!char.IsAsciiDigit(c)) return null;
        }
        return int.TryParse(digits, NumberStyles.None, CultureInfo.InvariantCulture, out int n) && n >= 1 ? n : null;
    }

    /// <summary>The doc of the path with <paramref name="n"/>.</summary>
    public AplDoc DocOf(int n)
    {
        string text = n.ToString(CultureInfo.InvariantCulture);
        return new AplDoc(Doc.Label.Replace(Number, text), Doc.Description.Replace(Number, text));
    }
}
