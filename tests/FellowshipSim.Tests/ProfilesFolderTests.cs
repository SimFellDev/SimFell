using System.Text.Json;
using FellowshipSim.Cli;
using FellowshipSim.Core;
using FellowshipSim.Engine;

namespace FellowshipSim.Tests;

public class ProfilesFolderTests
{
    private const string Extension = ".simc";

    private static string Root { get; } = Path.Combine(TestPaths.RepositoryRoot, "profiles");

    private static IEnumerable<string> HeroSlugs => Catalog.Heroes.Keys.Select(h => h.ToLowerInvariant());

    public static TheoryData<string> Folders
    {
        get
        {
            var folders = new TheoryData<string>();
            foreach (string folder in Directory.GetDirectories(Root)) folders.Add(Path.GetFileName(folder));
            return folders;
        }
    }

    public static TheoryData<string, string> Files
    {
        get
        {
            var files = new TheoryData<string, string>();
            foreach (string folder in Directory.GetDirectories(Root))
            {
                foreach (string file in Directory.GetFiles(folder)) files.Add(Path.GetFileName(folder), Path.GetFileName(file));
            }
            return files;
        }
    }

    [Fact]
    public void The_Profiles_Folder_Has_A_Folder_And_Every_File_Is_In_A_Folder()
    {
        Assert.NotEmpty(Directory.GetDirectories(Root));
        Assert.Empty(Directory.GetFiles(Root));
    }

    [Theory]
    [MemberData(nameof(Folders))]
    public void A_Folder_Has_A_File_For_Every_Catalog_Hero(string folder)
    {
        var files = Directory.GetFiles(Path.Combine(Root, folder)).Select(Path.GetFileName).Order(StringComparer.Ordinal);

        Assert.Equal(HeroSlugs.Select(h => $"{folder}_{h}{Extension}").Order(StringComparer.Ordinal), files);
    }

    [Theory]
    [MemberData(nameof(Folders))]
    public void The_Files_Of_A_Folder_Have_The_Same_Dungeon(string folder)
    {
        var dungeons = Directory.GetFiles(Path.Combine(Root, folder)).Select(f => SimProfile.Load(f).Settings.Dungeon?.Format()).Distinct().ToList();

        Assert.NotNull(Assert.Single(dungeons));
    }

    [Theory]
    [MemberData(nameof(Files))]
    public void A_File_Is_Named_After_Its_Folder_And_A_Catalog_Hero_And_Parses_To_That_Hero_And_Name(string folder, string file)
    {
        Assert.EndsWith(Extension, file);
        string name = Path.GetFileNameWithoutExtension(file);
        Assert.StartsWith(folder + "_", name);
        string slug = name[(folder.Length + 1)..];
        string hero = Assert.Single(Catalog.Heroes.Keys, h => h.ToLowerInvariant() == slug);
        string text = File.ReadAllText(Path.Combine(Root, folder, file));

        Assert.Empty(SimProfile.Problems(text));
        var profile = SimProfile.Parse(text).Profile;
        Assert.Equal(hero, profile.Build.Hero, StringComparer.OrdinalIgnoreCase);
        Assert.Equal(name, profile.Build.Name);
        Assert.NotEmpty(profile.ActionList);
        Assert.DoesNotContain("#", text);
    }

    [Theory]
    [MemberData(nameof(Files))]
    public void A_Files_Text_With_The_Options_Lines_Parses_To_The_Sim_Profile_The_Cli_Reads(string folder, string file)
    {
        string text = File.ReadAllText(Path.Combine(Root, folder, file));
        var options = CliOptions.Of(new SimfellCommand().Parse(["--profile", file, "--iterations", "10", "--threads", "1"], SimfellCommand.ParserConfiguration));

        var read = options.Read(text);
        var parsed = SimProfile.Parse(options.Text(text));

        Assert.Equal(read.Format(), parsed.Format());
        Assert.Equal(JsonSerializer.Serialize(read.Profile.Build), JsonSerializer.Serialize(parsed.Profile.Build));
    }

    [Theory]
    [MemberData(nameof(Files))]
    public async Task A_File_Sims_10_Iterations_Of_Its_Own_Fight(string folder, string file)
    {
        var sim = SimProfile.Parse(File.ReadAllText(Path.Combine(Root, folder, file)) + "\niterations=10\nthreads=1\n");

        var result = await new LocalSimEngine().SimulateAsync(sim.Profile, sim.Settings);

        Assert.Equal(10, result.Iterations);
        Assert.True(result.MeanDps > 0, $"{file} did no damage");
    }
}
