using System.Text.Json;
using System.Text.Json.Nodes;
using FellowshipSim.Core.Import;
using FellowshipSim.Engine.Replay;
using Xunit.Abstractions;

namespace FellowshipSim.Tests;

public class GearArmorLogTests(ITestOutputHelper output)
{
    [Fact]
    public void A_Tanks_Logged_Armor_Has_The_Armor_Of_The_Worn_Items_Stoics_Teachings_And_The_Oak()
    {
        var differences = new List<string>();
        var players = 0;
        foreach (var path in Directory.Exists(WholeFightFiles.FightsDirectory) ? Directory.GetFiles(WholeFightFiles.FightsDirectory, "*.raw.json").Order() : Enumerable.Empty<string>())
        {
            using var doc = JsonDocument.Parse(File.ReadAllBytes(path));
            var actors = doc.RootElement.GetProperty("master_data").GetProperty("actors").EnumerateArray()
                .ToDictionary(a => a.GetProperty("id").GetInt32(), a => a.GetProperty("subType").GetString()!);
            foreach (var logEvent in doc.RootElement.GetProperty("events").EnumerateArray())
            {
                if (logEvent.GetProperty("type").GetString() != "combatantinfo") continue;
                if (!actors.TryGetValue(logEvent.GetProperty("sourceID").GetInt32(), out var hero) || hero is not ("Helena" or "Xavian" or "Meiko")) continue;
                var build = CharacterReader.FromCombatantInfo(JsonNode.Parse(logEvent.GetRawText())!.AsObject(), "player", hero);
                players++;
                var logged = build.Armor;
                var gear = Math.Round(build.GearSheetArmor());
                output.WriteLine($"{hero}: log {logged}, gear {gear}, {Path.GetFileName(path)}");
                if (gear != logged) differences.Add($"{hero}: log {logged}, gear {gear}, {Path.GetFileName(path)}");
            }
        }
        output.WriteLine($"{players} tanks, {differences.Count} with another armor.");
        Assert.Empty(differences);
    }
}
