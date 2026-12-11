using System.Text.Json;
using FellowshipSim.Cli;
using FellowshipSim.Core;
using FellowshipSim.Core.APL;
using FellowshipSim.Core.Dungeons;
using FellowshipSim.Core.Import;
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
    [MemberData(nameof(Files))]
    public void A_File_Is_Named_After_Its_Folder_And_A_Catalog_Hero_And_Has_That_Heros_Character_Lines_Alone(string folder, string file)
    {
        Assert.EndsWith(Extension, file);
        string name = Path.GetFileNameWithoutExtension(file);
        Assert.StartsWith(folder + "_", name);
        string slug = name[(folder.Length + 1)..];
        string hero = Assert.Single(Catalog.Heroes.Keys, h => h.ToLowerInvariant() == slug);
        string text = File.ReadAllText(Path.Combine(Root, folder, file));

        var profile = SimcProfile.Parse(text);
        Assert.Equal(hero, profile.Build.Hero, StringComparer.OrdinalIgnoreCase);
        Assert.Equal(name, profile.Build.Name);
        Assert.Empty(profile.ActionList);
        Assert.DoesNotContain("#", text);
    }

    [Theory]
    [MemberData(nameof(Files))]
    public void A_Files_Text_With_The_Options_Lines_Parses_To_The_Sim_Profile_The_Cli_Reads(string folder, string file)
    {
        string text = CliOptions.WithDefaultActionList(file, File.ReadAllText(Path.Combine(Root, folder, file)));
        var options = Options(file, "10");

        var read = options.Read(text);
        var parsed = SimProfile.Parse(options.Text(text));

        Assert.Equal(read.Format(), parsed.Format());
        Assert.Equal(JsonSerializer.Serialize(read.Profile.Build), JsonSerializer.Serialize(parsed.Profile.Build));
    }

    [Theory]
    [MemberData(nameof(Files))]
    public void A_Files_Sim_Has_Its_Heros_Default_Action_List_And_The_Default_Dungeon(string folder, string file)
    {
        string text = File.ReadAllText(Path.Combine(Root, folder, file));
        var sim = Options(file, "10").Read(CliOptions.WithDefaultActionList(file, text));

        Assert.Equal(SimcProfile.Parse(DefaultActionLists.Read(sim.Profile.Build.Hero, DefaultActionLists.DefaultName)!.Insert(0, text + "\n")).ActionList,
            sim.Profile.ActionList);
        Assert.Equal(DefaultDungeons.Default.Format(), sim.Settings.Dungeon?.Format());
        Assert.True(sim.Settings.IncomingDamage);
    }

    [Theory]
    [MemberData(nameof(Files))]
    public async Task A_File_Sims_10_Iterations_Of_The_Default_Dungeon(string folder, string file)
    {
        var sim = Options(file, "10").Read(CliOptions.WithDefaultActionList(file, File.ReadAllText(Path.Combine(Root, folder, file))));

        var result = await new LocalSimEngine().SimulateAsync(sim.Profile, sim.Settings);

        Assert.Equal(10, result.Iterations);
        Assert.True(result.MeanDps > 0, $"{file} did no damage");
    }

    private static CliOptions Options(string file, string iterations) =>
        CliOptions.Of(new SimfellCommand().Parse(["--profile", file, "--dungeon", DefaultDungeons.DefaultName, "--iterations", iterations, "--threads", "1"],
            SimfellCommand.ParserConfiguration));
}
