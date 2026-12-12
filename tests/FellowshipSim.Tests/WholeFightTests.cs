using System.Text.Json;
using FellowshipSim.Core.Dungeons;
using FellowshipSim.Engine.Replay;
using Xunit.Abstractions;

namespace FellowshipSim.Tests;

public class WholeFightTests(ITestOutputHelper output)
{
    [Fact]
    public void Each_Whole_Fight_File_Reads_Into_A_Dungeon_Text_DungeonProfile_Parses()
    {
        var files = WholeFightFiles.All();
        if (files.Count == 0) output.WriteLine("No whole-fight files in data/fights.");
        var dungeons = new SortedSet<string>(StringComparer.Ordinal);
        var notEternal = new List<string>();
        foreach (var path in files)
        {
            using var document = WholeFight.ToDungeonFight(File.ReadAllBytes(path));
            var name = Path.GetFileName(path);
            var level = document.RootElement.GetProperty("fight").GetProperty("difficultyLevel").GetInt32();
            if (WholeFightFiles.DifficultyOf(document) == null)
            {
                notEternal.Add($"{name} (level {level})");
                Assert.Throws<ArgumentException>(() => DungeonReader.FromFight(document.RootElement));
                continue;
            }
            var dungeon = DungeonReader.FromFight(document.RootElement);
            var parsed = DungeonProfile.Parse(dungeon.Format());

            Assert.True(parsed.Pulls.Count > 0, $"{name} has no pull.");
            Assert.Null(parsed.Problem());
            Assert.Equal(dungeon.Name, parsed.Name);
            Assert.Equal(dungeon.Pulls.Sum(p => p.Groups.Sum(g => g.Count)), parsed.Pulls.Sum(p => p.Groups.Sum(g => g.Count)));
            dungeons.Add(dungeon.Name);
        }
        output.WriteLine($"{dungeons.Count} dungeons: {string.Join(", ", dungeons)}");
        output.WriteLine($"No Eternal level: {string.Join("; ", notEternal)}");
    }

    [Fact]
    public void A_Whole_Fights_Dungeon_Has_Every_Enemy_Of_A_Players_Slice()
    {
        var files = WholeFightFiles.All();
        if (files.Count == 0) output.WriteLine("No whole-fight files in data/fights.");
        var compared = 0;
        var noContact = 0;
        foreach (var path in files)
        {
            using var whole = WholeFight.ToDungeonFight(File.ReadAllBytes(path));
            if (WholeFightFiles.DifficultyOf(whole) == null) continue;
            var wholeEnemies = Enemies(DungeonReader.FromFight(whole.RootElement));
            foreach (var slicePath in WholeFightFiles.SlicesOf(path))
            {
                using var slice = WholeFight.ToDungeonFight(File.ReadAllBytes(slicePath));
                if (ContactKeys(slice).Count == 0)
                {
                    noContact++;
                    continue;
                }
                var sliceEnemies = Enemies(DungeonReader.FromFight(slice.RootElement));
                compared++;

                foreach (var (creature, count) in sliceEnemies)
                {
                    Assert.True(wholeEnemies.GetValueOrDefault(creature) >= count,
                        $"{Path.GetFileName(slicePath)}: {count} {creature} in the slice, {wholeEnemies.GetValueOrDefault(creature)} in the whole fight.");
                }
                Assert.True(ContactKeys(whole).IsSupersetOf(ContactKeys(slice)), $"{Path.GetFileName(slicePath)} has a contact the whole fight lacks.");
            }
        }
        output.WriteLine($"{compared} slices compared with their whole fight, {noContact} slices with no enemy contact.");
    }

    private static Dictionary<string, int> Enemies(DungeonProfile dungeon) =>
        dungeon.Pulls.SelectMany(p => p.Groups).GroupBy(g => g.Name).ToDictionary(g => g.Key, g => g.Sum(x => x.Count));

    private readonly record struct EnemyContact(int Id, int Instance);

    private static HashSet<EnemyContact> ContactKeys(JsonDocument fight) =>
        fight.RootElement.GetProperty("enemy_contacts").EnumerateArray().Select(c => new EnemyContact(c.GetProperty("id").GetInt32(), c.GetProperty("instance").GetInt32())).ToHashSet();
}
