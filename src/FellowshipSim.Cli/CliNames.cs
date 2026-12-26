using System.Text.Json;

namespace FellowshipSim.Cli;

public static class CliNames
{
    public static string Of<T>(T value) where T : struct, Enum => JsonNamingPolicy.KebabCaseLower.ConvertName(value.ToString());

    public static IReadOnlyList<string> All<T>() where T : struct, Enum => [.. Enum.GetValues<T>().Select(Of)];

    public static T? Find<T>(IEnumerable<T> values, Func<T, string> nameOf, string text) where T : struct =>
        values.Where(v => nameOf(v).Equals(text.Trim(), StringComparison.OrdinalIgnoreCase)).Select(v => (T?)v).FirstOrDefault();
}
