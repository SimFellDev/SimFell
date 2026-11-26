using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Dungeons;
using FellowshipSim.Core.Engine;
using FellowshipSim.Engine;
using FellowshipSim.Engine.Replay;
using Xunit.Abstractions;

namespace FellowshipSim.Tests;

/// <summary>The settings <c>enemy</c> and <c>enemy_difficulty</c>, and a dungeon group's <c>creature</c> key.</summary>
public class EnemySettingsTests(ITestOutputHelper output)
{
    private const string Character = "helena=\"t\"\nprimary_stat=200\nstamina=500\n";

    [Theory]
    [InlineData("enemy=128", 128)]
    [InlineData("enemy=Barbarous Lasher", 128)]
    [InlineData("enemy=\"Raging Ice Elemental\"", 160)]
    public void The_Enemy_Setting_Reads_A_Creature_ID_Or_Name_And_Writes_The_ID(string line, int id)
    {
        var profile = SimProfile.Parse(Character + "incoming_damage=true\n" + line + "\nenemy_difficulty=35\n");
        Assert.Equal(id, profile.Settings.Enemy);
        Assert.Equal(35, profile.Settings.EnemyDifficulty);
        Assert.Equal(id, profile.Settings.Fight.Enemy);
        Assert.Equal(35, profile.Settings.Fight.EnemyDifficulty);
        string text = profile.Format();
        Assert.Contains($"\nenemy={id}\n", text.Replace("\r", ""));
        Assert.Equal(text, SimProfile.Parse(text).Format());
        Assert.Empty(SimProfile.Problems(text));
    }

    [Fact]
    public void With_No_Line_The_Enemy_Is_None_At_47_And_No_Line_Is_Written()
    {
        var profile = SimProfile.Parse(Character + "incoming_damage=true\n");
        Assert.Null(profile.Settings.Enemy);
        Assert.Equal(47, profile.Settings.EnemyDifficulty);
        Assert.DoesNotContain("enemy", profile.Format());
    }

    [Theory]
    [InlineData("enemy=999999")]
    [InlineData("enemy=Not A Creature")]
    [InlineData("enemy=Ice Shardling")]
    [InlineData("enemy_difficulty=20")]
    [InlineData("enemy_difficulty=x")]
    public void A_Bad_Enemy_Line_Is_A_Problem_Of_Its_Line(string line)
    {
        var problems = SimProfile.Problems(Character + "incoming_damage=true\n" + line + "\n");
        var problem = Assert.Single(problems);
        Assert.Equal(5, problem.Line);
    }

    [Fact]
    public void The_Settings_Have_The_Two_Keys()
    {
        Assert.Contains(SimProfile.Enemy, SimProfile.SettingNames);
        Assert.Contains(SimProfile.EnemyDifficulty, SimProfile.SettingNames);
        Assert.Contains("creature", DungeonProfile.GroupKeys);
    }

    [Fact]
    public void A_Group_Line_With_A_Creature_Round_Trips_Through_Its_Text()
    {
        const string text = "dungeon=Test\ndifficulty=27\ntime_limit=600\npull.1=/duration=40\n" +
                            "pull.1+=/count=2,name=\"Ice Shardling\",creature=161,hit_points=100\n" +
                            "pull.1+=/count=1,name=\"Barbarous Lasher\"\n";
        var dungeon = DungeonProfile.Parse(text);
        Assert.Equal(161, dungeon.Pulls[0].Groups[0].CreatureId);
        Assert.Equal(161, dungeon.Pulls[0].Groups[0].Creature!.Id);
        // Ice Shardling is the name of creatures 152 and 161: with no key the group has no creature.
        Assert.Null((dungeon.Pulls[0].Groups[0] with { CreatureId = null }).Creature);
        Assert.Null(dungeon.Pulls[0].Groups[1].CreatureId);
        Assert.Equal(128, dungeon.Pulls[0].Groups[1].Creature!.Id);
        Assert.Equal(dungeon.Format(), DungeonProfile.Parse(dungeon.Format()).Format());
        Assert.Contains(",creature=161,", dungeon.Format());
        Assert.Throws<FormatException>(() => DungeonProfile.Parse(text.Replace("creature=161", "creature=999999")));
    }

    [Fact]
    public void FromFight_Writes_Each_Groups_Creature_From_The_Enemys_Game_ID()
    {
        var shardlings = GameCreatures.Named("Ice Shardling").Select(c => c.Id).Order().ToList();
        Assert.Equal([152, 161], shardlings);
        int files = 0;
        string? both = null;
        foreach (string path in WholeFightFiles.All())
        {
            using var document = WholeFight.ToDungeonFight(File.ReadAllBytes(path));
            if (DifficultyScaling.WithDifficulty(document.RootElement.GetProperty("fight").GetProperty("difficultyLevel").GetInt32()) == null) continue;
            var dungeon = DungeonReader.FromFight(document.RootElement);
            files++;
            var groups = dungeon.Pulls.SelectMany(p => p.Groups).ToList();
            Assert.All(groups, g => Assert.Equal(g.Name, GameCreatures.ById(g.CreatureId!.Value)!.Name));
            Assert.Equal(dungeon.Format(), DungeonProfile.Parse(dungeon.Format()).Format());
            var ids = groups.Where(g => g.Name == "Ice Shardling").Select(g => g.CreatureId!.Value).Distinct().Order().ToList();
            if (ids.Count == 2) both ??= Path.GetFileName(path);
        }
        output.WriteLine($"{files} whole-fight files; both Ice Shardling creatures in {both ?? "none"}");
        if (files == 0) return;
        Assert.NotNull(both);
    }
}
