using System.Text.Json;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Dungeons;
using FellowshipSim.Core.Dungeons.Affixes;
using FellowshipSim.Engine.Replay;
using Xunit.Abstractions;

namespace FellowshipSim.Tests;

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
            if (WholeFightFiles.DifficultyOf(document) == null) continue;
            var dungeon = DungeonReader.FromFight(document.RootElement);
            Assert.Equal(logged.Select(id => DungeonAffix.ById(id)!.Key).Distinct(), dungeon.Affixes);
            Assert.Equal(dungeon.Affixes, DungeonProfile.Parse(dungeon.Format()).Affixes);
        }
        output.WriteLine($"{dungeons.Count} dungeons, affixes {string.Join(", ", ids)}");
        var named = GameDungeon.All.Select(d => d.Name).ToHashSet(StringComparer.Ordinal);
        Assert.All(dungeons, d => Assert.Contains(d, named));
        if (files.Count > 0) Assert.InRange(dungeons.Count, 12, named.Count);
    }
}
