using System.Net;
using System.Text.Json;
using FellowshipSim.Engine;

namespace FellowshipSim.Tests;

public class ReportsFolderTests
{
    private const string Json = ".json";
    private const string Html = ".html";

    private static string Root { get; } = Path.Combine(TestPaths.RepositoryRoot, "reports");

    private static string Profiles { get; } = Path.Combine(TestPaths.RepositoryRoot, "profiles");

    private static IEnumerable<string> PatchNames => Directory.GetFiles(Root, "*" + Json).Select(f => Path.GetFileNameWithoutExtension(f));

    public static TheoryData<string> Patches
    {
        get
        {
            var patches = new TheoryData<string>();
            foreach (string patch in PatchNames) patches.Add(patch);
            return patches;
        }
    }

    private static SimProfileReport Report(string patch) =>
        JsonSerializer.Deserialize<SimProfileReport>(File.ReadAllText(Path.Combine(Root, patch + Json)), JsonSerializerOptions.Web)!;

    [Fact]
    public void The_Reports_Folder_Has_A_Json_File_And_An_Html_File_For_Each_Patch_And_No_Folder()
    {
        var patches = PatchNames.ToList();

        Assert.NotEmpty(patches);
        Assert.Equal(patches.SelectMany(p => new[] { p + Html, p + Json }).Order(StringComparer.Ordinal),
            Directory.GetFiles(Root).Select(Path.GetFileName).Order(StringComparer.Ordinal));
        Assert.Empty(Directory.GetDirectories(Root));
    }

    [Theory]
    [MemberData(nameof(Patches))]
    public void A_Report_Is_Named_After_A_Folder_Of_Profiles(string patch)
    {
        Assert.True(Directory.Exists(Path.Combine(Profiles, patch)), $"profiles/ has no {patch} folder");
    }

    [Theory]
    [MemberData(nameof(Patches))]
    public void A_Report_Reads_As_A_SimProfileReport_With_A_Row_For_Each_File_Of_Its_Profiles_Folder(string patch)
    {
        var files = Directory.GetFiles(Path.Combine(Profiles, patch)).Select(Path.GetFileNameWithoutExtension).Order(StringComparer.Ordinal);

        Assert.Equal(files, Report(patch).Rows.Select(r => r.ProfileName).Order(StringComparer.Ordinal));
    }

    [Theory]
    [MemberData(nameof(Patches))]
    public void A_Reports_Head_Has_The_Fight_And_The_Iterations_Of_Every_Row(string patch)
    {
        var head = SimProfileReportHead.Of(Report(patch));

        Assert.NotEmpty(head.Fight);
        Assert.NotNull(head.Iterations);
    }

    [Theory]
    [MemberData(nameof(Patches))]
    public void A_Reports_Page_Has_A_Table_Row_For_Each_Row_Of_The_Report(string patch)
    {
        string page = File.ReadAllText(Path.Combine(Root, patch + Html));

        Assert.All(Report(patch).Rows, row => Assert.Contains(
            $"<tr class=\"hero-row\" data-hero=\"{WebUtility.HtmlEncode(row.Hero)}\" data-profile=\"{WebUtility.HtmlEncode(row.ProfileName)}\">", page));
    }
}
