using System.Text.Json;
using System.Text.Json.Nodes;
using FellowshipSim.Core;
using FellowshipSim.Core.Customization.Gems;
using FellowshipSim.Core.Customization.RelicPassives;
using FellowshipSim.Engine.Replay;
using Xunit.Abstractions;

namespace FellowshipSim.Tests;

/// <summary>
/// A combatantinfo's <c>armor</c> has Stoic's Teachings' Armor (<see cref="Diamond.StoicsTeachingsArmorAt"/>) in it: in every
/// player of every whole-fight file in data/fights, the logged armor is at least the sum of the gear's Armor attributes plus the
/// node's Armor at the player's Diamond power, and in the players with no other Armor term it is that sum exactly. The build's
/// <c>Armor</c> is the logged total, so a bound Stoic's Teachings adds none. With no files it does nothing.
/// </summary>
public class StoicsTeachingsLogTests(ITestOutputHelper output)
{
    [Fact]
    public void The_Logged_Armor_Has_The_Gears_Armor_And_Stoics_Teachings()
    {
        int players = 0, withNode = 0, exact = 0, under = 0;
        foreach (string path in WholeFightFiles.All())
        {
            using var doc = JsonDocument.Parse(File.ReadAllBytes(path));
            var actors = doc.RootElement.GetProperty("master_data").GetProperty("actors").EnumerateArray()
                .ToDictionary(a => a.GetProperty("id").GetInt32(), a => a.GetProperty("subType").GetString()!);
            foreach (var e in doc.RootElement.GetProperty("events").EnumerateArray())
            {
                if (e.GetProperty("type").GetString() != "combatantinfo") continue;
                int source = e.GetProperty("sourceID").GetInt32();
                if (!actors.TryGetValue(source, out string? hero)) continue;
                double gear = 0;
                foreach (var item in e.GetProperty("gear").EnumerateArray())
                {
                    if (!item.TryGetProperty("attributes", out var attributes)) continue;
                    foreach (var a in attributes.EnumerateArray())
                        if (a.GetProperty("name").GetString() == "Armor") gear += a.GetProperty("value").GetDouble();
                }
                var build = CharacterReader.FromCombatantInfo(JsonNode.Parse(e.GetRawText())!.AsObject(), "player", hero);
                double multiplier = new[] { build.Relic1ItemId, build.Relic2ItemId }.Select(Catalog.RelicPassiveOfItem).OfType<RelicPassive>()
                    .Aggregate(1.0, (m, r) => m * r.GemPowerMultiplier);
                double stoic = build.GemPower.TryGetValue(GemColor.Diamond, out double diamond)
                    ? Diamond.StoicsTeachingsArmorAt(Math.Floor(diamond * multiplier)) : 0.0;
                double logged = e.GetProperty("armor").GetDouble();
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
