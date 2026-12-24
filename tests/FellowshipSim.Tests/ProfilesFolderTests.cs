using FellowshipSim.Cli;
using FellowshipSim.Core;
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
            foreach (var folder in Directory.GetDirectories(Root)) folders.Add(Path.GetFileName(folder));
            return folders;
        }
    }

    public static TheoryData<string, string> Files
    {
        get
        {
            var files = new TheoryData<string, string>();
            foreach (var folder in Directory.GetDirectories(Root))
            {
                foreach (var file in Directory.GetFiles(folder)) files.Add(Path.GetFileName(folder), Path.GetFileName(file));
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
        var name = Path.GetFileNameWithoutExtension(file);
        Assert.StartsWith(folder + "_", name);
        var slug = name[(folder.Length + 1)..];
        var hero = Assert.Single(Catalog.Heroes.Keys, h => h.ToLowerInvariant() == slug);
        var text = File.ReadAllText(Path.Combine(Root, folder, file));

        var profile = SimcProfile.Parse(text);
        Assert.Equal(hero, profile.Build.Hero, StringComparer.OrdinalIgnoreCase);
        Assert.Equal(name, profile.Build.Name);
        Assert.Empty(profile.ActionList);
        Assert.DoesNotContain("#", text);
    }

    [Theory]
    [MemberData(nameof(Files))]
    public void A_File_Has_An_Item_In_Each_Gear_Slot_And_No_Stat_Line(string folder, string file)
    {
        var text = File.ReadAllText(Path.Combine(Root, folder, file));
        var keys = text.Split('\n').Select(l => l.Split('=')[0]);

        Assert.Empty(keys.Intersect([.. SimcProfile.StatKeys, SimcProfile.StatsFromOldProfileKey]));
        Assert.Equal(GearSlots.All.Order(), SimcProfile.Parse(text).Build.Gear.Select(p => p.Slot).Order());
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
