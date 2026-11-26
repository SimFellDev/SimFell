using System.Text.Json;
using FellowshipSim.Core.Dungeons;
using FellowshipSim.Core.Dungeons.Affixes;
using FellowshipSim.Engine.Replay;
using Xunit.Abstractions;

namespace FellowshipSim.Tests;

/// <summary>
/// Dungeon affixes against the whole-fight files in data/fights: each file's <c>dungeonstart</c> affixes have a class and the
/// import writes them, and Storm Shield's bolt on a member is the logged amount. Without whole-fight files it does nothing.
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

    // Eternal 24 (difficulty 44) and Eternal 27 (difficulty 47), a fight each.
    [Theory]
    [InlineData("Hzc78X3TFPvMVnhb_fight3.raw.json", 44)]
    [InlineData("VTghN4MvYn73PW9k_fight1.raw.json", 47)]
    public void Storms_Shields_Bolt_On_A_Member_Is_Within_Five_Percent_Of_The_Logged_Unmitigated_Amount(string file, int difficulty)
    {
        string path = Path.Combine(TestPaths.RepositoryRoot, "data", "fights", file);
        if (!File.Exists(path))
        {
            output.WriteLine($"No {file} in data/fights.");
            return;
        }
        using var document = JsonDocument.Parse(File.ReadAllBytes(path));
        var hits = new List<(double Time, double Unmitigated)>();
        foreach (var e in document.RootElement.GetProperty("events").EnumerateArray())
        {
            if (e.GetProperty("type").GetString() != "damage" || !e.TryGetProperty("sourceID", out var source) || source.GetInt32() != -1) continue;
            if (!e.TryGetProperty("abilityGameID", out var ability) || ability.GetInt32() != StormShield.AffixAbilityId) continue;
            hits.Add((e.GetProperty("timestamp").GetDouble(), e.GetProperty("unmitigatedAmount").GetDouble()));
        }
        // One bolt is the hits within 1.5 s; a bolt on the party's four members is a full one.
        var bolts = new List<List<double>>();
        double last = double.MinValue;
        foreach (var (time, amount) in hits.OrderBy(h => h.Time))
        {
            if (time - last > 1500) bolts.Add([]);
            last = time;
            bolts[^1].Add(amount);
        }
        var perMember = bolts.Where(b => b.Count == 4).SelectMany(b => b).Order().ToList();
        Assert.True(perMember.Count >= 40, $"{perMember.Count} hits of full bolts.");
        double median = perMember[perMember.Count / 2];
        double expected = StormShield.BoltDamage * DifficultyScaling.WithDifficulty(difficulty)!.Damage / 4;
        output.WriteLine($"{file}: {bolts.Count} bolts, median {median:F0}, expected {expected:F0}, ratio {median / expected:F3}");
        Assert.InRange(median / expected, 0.95, 1.05);
    }
}
