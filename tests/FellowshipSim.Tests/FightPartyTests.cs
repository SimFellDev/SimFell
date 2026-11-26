using System.Text.Json;
using FellowshipSim.Engine.Replay;
using Xunit.Abstractions;

namespace FellowshipSim.Tests;

/// <summary>
/// The party of each whole-fight file in data/fights: four players with the hero of their actor and the totals of their
/// <c>combatantinfo</c>. Without whole-fight files it does nothing.
/// </summary>
public class FightPartyTests(ITestOutputHelper output)
{
    [Fact]
    public void Each_Whole_Fight_File_Has_A_Party_Of_Four_Players()
    {
        var files = WholeFightFiles.All();
        if (files.Count == 0) output.WriteLine("No whole-fight files in data/fights.");
        foreach (string path in files)
        {
            byte[] raw = File.ReadAllBytes(path);
            var party = FightParty.Read(raw);

            Assert.True(party.Members.Count == 4, $"{Path.GetFileName(path)} has {party.Members.Count} players.");
            Assert.Equal(party.Members.Select(m => m.ActorId).Order(), party.Members.Select(m => m.ActorId));
            var head = RawFightHead.Read(raw);
            var friendly = head["fight"]["friendlyPlayers"].Items.Select(p => (int)RawFightValue.Num(p)).ToHashSet();
            var actors = head["master_data"]["actors"].Items.ToDictionary(a => (int)RawFightValue.Num(a["id"]));
            foreach (var m in party.Members)
            {
                Assert.Contains(m.ActorId, friendly);
                Assert.Equal(RawFightValue.Str(actors[m.ActorId]["name"]), m.Name);
                Assert.Equal(RawFightValue.Str(actors[m.ActorId]["subType"]), m.Hero);
                Assert.NotEqual("Unknown", m.Hero);
                Assert.True(m.MaxHealth > 0 && m.Stamina > 0 && m.Armor > 0, $"{Path.GetFileName(path)}: {m.Name} has no health, Stamina or Armor.");
            }
        }
    }

    [Fact]
    public void A_Player_Of_The_Hero_Unknown_Without_Combatantinfo_Is_No_Member()
    {
        // The fifth friendly player of b649dhNptyW132Tm fight 5 is Shadowelit as the hero Unknown, besides Shadowelit the Xavian.
        string path = Path.Combine(TestPaths.RepositoryRoot, "data", "fights", "b649dhNptyW132Tm_fight5.raw.json");
        if (!File.Exists(path))
        {
            output.WriteLine($"No {path}.");
            return;
        }
        var party = FightParty.Read(File.ReadAllBytes(path));

        Assert.Equal(["Ardeos", "Mara", "Xavian", "Sylvie"], party.Members.OrderByDescending(m => m.ActorId).Select(m => m.Hero));
        Assert.DoesNotContain(party.Members, m => m.ActorId == 1);
    }
}
