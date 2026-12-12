using System.Text.Json;
using System.Text.Json.Nodes;
using FellowshipSim.Core;
using FellowshipSim.Core.Customization.Gems;
using FellowshipSim.Core.Customization.RelicPassives;
using FellowshipSim.Engine.Replay;
using Xunit.Abstractions;

namespace FellowshipSim.Tests;

public class StoicsTeachingsLogTests(ITestOutputHelper output)
{
    [Fact]
    public void The_Logged_Armor_Has_The_Gears_Armor_And_Stoics_Teachings()
    {
        var players = 0;
        var withNode = 0;
        var exact = 0;
        var under = 0;
        foreach (var path in WholeFightFiles.All())
        {
            using var doc = JsonDocument.Parse(File.ReadAllBytes(path));
            var actors = doc.RootElement.GetProperty("master_data").GetProperty("actors").EnumerateArray()
                .ToDictionary(a => a.GetProperty("id").GetInt32(), a => a.GetProperty("subType").GetString()!);
            foreach (var logEvent in doc.RootElement.GetProperty("events").EnumerateArray())
            {
                if (logEvent.GetProperty("type").GetString() != "combatantinfo") continue;
                var source = logEvent.GetProperty("sourceID").GetInt32();
                if (!actors.TryGetValue(source, out var hero)) continue;
                var gear = 0.0;
                foreach (var item in logEvent.GetProperty("gear").EnumerateArray())
                {
                    if (!item.TryGetProperty("attributes", out var attributes)) continue;
                    foreach (var attribute in attributes.EnumerateArray())
                        if (attribute.GetProperty("name").GetString() == "Armor") gear += attribute.GetProperty("value").GetDouble();
                }
                var build = CharacterReader.FromCombatantInfo(JsonNode.Parse(logEvent.GetRawText())!.AsObject(), "player", hero);
                var multiplier = new[] { build.Relic1ItemId, build.Relic2ItemId }.Select(Catalog.RelicPassiveOfItem).OfType<RelicPassive>()
                    .Aggregate(1.0, (m, r) => m * r.GemPowerMultiplier);
                var stoic = build.GemPower.TryGetValue(GemColor.Diamond, out var diamond)
                    ? Diamond.StoicsTeachingsArmorAt(Math.Floor(diamond * multiplier)) : 0.0;
                var logged = logEvent.GetProperty("armor").GetDouble();
                players++;
                if (logged < gear + stoic - 1e-9) under++;
                if (stoic > 0)
                {
                    withNode++;
                    if (Math.Abs(logged - gear - stoic) < 1e-9) exact++;
                }
            }
        }
        output.WriteLine($"{players} players, {withNode} with Stoic's Teachings, {exact} of them with the gear's Armor and the node's alone, {under} under it.");
        Assert.Equal(0, under);
        Assert.Equal(withNode > 0, exact > 0);
    }
}
