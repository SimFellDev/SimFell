using System.Text.RegularExpressions;

namespace FellowshipSim.Tests;

/// <summary>
/// The whole-fight files of data/fights (<c>&lt;report&gt;_fight&lt;N&gt;.raw.json</c>), and a player's slice of a fight
/// (<c>&lt;report&gt;_fight&lt;N&gt;_p&lt;player&gt;.raw.json</c>). With no data folder there are none, and a test over them has
/// nothing to check.
/// </summary>
internal static partial class WholeFightFiles
{
    private static string FightsDirectory => Path.Combine(TestPaths.RepositoryRoot, "data", "fights");

    /// <summary>Every whole-fight file's path, in name order.</summary>
    public static IReadOnlyList<string> All() =>
        Directory.Exists(FightsDirectory)
            ? Directory.GetFiles(FightsDirectory, "*.raw.json").Where(f => !PlayerSlice().IsMatch(Path.GetFileName(f))).Order().ToList()
            : [];

    /// <summary>The paths of the slices of the fight a whole-fight file holds.</summary>
    public static IReadOnlyList<string> SlicesOf(string wholeFightPath)
    {
        string stem = Path.GetFileName(wholeFightPath)[..^".raw.json".Length];
        return Directory.GetFiles(FightsDirectory, $"{stem}_p*.raw.json").Order().ToList();
    }

    [GeneratedRegex(@"_p\d+\.raw\.json$")]
    private static partial Regex PlayerSlice();
}
