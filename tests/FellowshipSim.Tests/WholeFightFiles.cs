using System.Text.RegularExpressions;

namespace FellowshipSim.Tests;

internal static partial class WholeFightFiles
{
    private static string FightsDirectory => Path.Combine(TestPaths.RepositoryRoot, "data", "fights");

    public static IReadOnlyList<string> All() =>
        Directory.Exists(FightsDirectory)
            ? Directory.GetFiles(FightsDirectory, "*.raw.json").Where(f => !PlayerSlice().IsMatch(Path.GetFileName(f))).Order().ToList()
            : [];

    public static IReadOnlyList<string> SlicesOf(string wholeFightPath)
    {
        string stem = Path.GetFileName(wholeFightPath)[..^".raw.json".Length];
        return Directory.GetFiles(FightsDirectory, $"{stem}_p*.raw.json").Order().ToList();
    }

    [GeneratedRegex(@"_p\d+\.raw\.json$")]
    private static partial Regex PlayerSlice();
}
