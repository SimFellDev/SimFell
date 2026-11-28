using System.Text.Json;
using FellowshipSim.Core.Dungeons;
using FellowshipSim.Core.Dungeons.Affixes;
using FellowshipSim.Engine.Replay;
using Xunit.Abstractions;

namespace FellowshipSim.Tests;

/// <summary>
/// Dungeon affixes against the whole-fight files in data/fights: each file's <c>dungeonstart</c> affixes have a class and the
/// import writes them. Without whole-fight files it does nothing.
/// </summary>
public class DungeonAffixLogTests(ITestOutputHelper output)
{
    private static IEnumerable<int> AffixesOf(JsonElement dungeonFight) => dungeonFight.GetProperty("affixes").EnumerateArray().Select(a => a.GetInt32());

    [Fact]
    public void Every_Affix_Of_A_Dungeonstart_Event_Has_A_Class_And_The_Import_Writes_It()
    {
        var files = WholeFightFiles.All();
        if (files.Count == 0) output.WriteLine("No whole-fight files in data/fights.");
        var ids = new SortedSet<int>();
        var dungeons = new SortedSet<string>(StringComparer.Ordinal);
        foreach (string path in files)
        {
            using var document = WholeFight.ToDungeonFight(File.ReadAllBytes(path));
            var logged = AffixesOf(document.RootElement).ToList();
            foreach (int id in logged)
            {
                ids.Add(id);
                Assert.True(DungeonAffix.ById(id) != null, $"{Path.GetFileName(path)}: affix {id} has no class.");
            }
            string zone = document.RootElement.GetProperty("fight").GetProperty("gameZone").GetProperty("name").GetString()!;
            dungeons.Add(zone);
            // A run of level 82 is no difficulty of the game's table and the import refuses it.
            int level = document.RootElement.GetProperty("fight").GetProperty("difficultyLevel").GetInt32();
            if (DifficultyScaling.WithDifficulty(level) == null) continue;
            var dungeon = DungeonReader.FromFight(document.RootElement);
            Assert.Equal(logged.Select(id => DungeonAffix.ById(id)!.Key).Distinct(), dungeon.Affixes);
            Assert.Equal(dungeon.Affixes, DungeonProfile.Parse(dungeon.Format()).Affixes);
        }
        output.WriteLine($"{dungeons.Count} dungeons, affixes {string.Join(", ", ids)}");
        if (files.Count > 0) Assert.Equal(12, dungeons.Count);
    }
}
