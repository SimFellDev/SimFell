using System.Text.RegularExpressions;

namespace FellowshipSim.Tests.Shell;

public partial class TooltipTests
{
    private readonly record struct LineAt(string Path, string Line, int Index);

    [GeneratedRegex(@"\stitle\s*=\s*""|AddAttribute\(\d+,\s*""title""|setAttribute\([""']title|\.title\s*=")]
    private static partial Regex TitleAttribute();

    [Fact]
    public void No_component_or_script_has_a_title_attribute()
    {
        var userInterfaceFolder = Path.Combine(TestPaths.RepositoryRoot, "src", "FellowshipSim.UI");
        var titles = Directory.EnumerateFiles(userInterfaceFolder, "*", SearchOption.AllDirectories)
            .Where(path => Path.GetExtension(path) is ".razor" or ".cs" or ".js")
            .Where(path => !path.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}")
                           && !path.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}"))
            .SelectMany(path => File.ReadLines(path).Select((line, i) => new LineAt(path, line, i)))
            .Where(l => TitleAttribute().IsMatch(l.Line))
            .Select(l => $"{Path.GetRelativePath(userInterfaceFolder, l.Path)}:{l.Index + 1}: {l.Line.Trim()}")
            .ToList();
        Assert.True(titles.Count == 0, string.Join(Environment.NewLine, titles));
    }
}
