using System.Globalization;

namespace FellowshipSim.Core.Dungeons;

public readonly record struct DeathCount(double Value, bool Percent = false)
{
    public int Of(int enemies) => Percent ? (int)Math.Ceiling(enemies * Value / Percentage.PerFraction - Tolerance.Comparison) : (int)Value;

    public string? Problem() => Percent
        ? Value > 0 && Value <= Percentage.PerFraction ? null : "a death percent is more than 0 and at most 100"
        : Value >= 1 && Value == Math.Floor(Value) ? null : "a death count is a whole number of at least 1";

    public override string ToString() =>
        Value.ToString(CultureInfo.InvariantCulture) + (Percent ? "%" : "");

    public static DeathCount Parse(string key, string text)
    {
        var percent = text.EndsWith('%');
        var number = percent ? text[..^1] : text;
        return double.TryParse(number, NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed)
            ? new DeathCount(parsed, percent)
            : throw new FormatException($"{key} is a number of enemies or a percent, not '{text}'");
    }
}
