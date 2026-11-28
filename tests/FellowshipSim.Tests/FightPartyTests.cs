using System.Text.Json;
using FellowshipSim.Core.Import;
using FellowshipSim.Engine.Replay;
using Xunit.Abstractions;

namespace FellowshipSim.Tests;

/// <summary>
/// The party of each whole-fight file in data/fights: four players with the hero of their actor and the totals of their
/// <c>combatantinfo</c>. Without whole-fight files it does nothing.
/// </summary>
public class FightPartyTests(ITestOutputHelper output)
{
    /// <summary>The one whole-fight file with a member of no <c>combatantinfo</c>: Faeyurae the Mara, 228 hits taken.</summary>
    private const string NoCombatantInfoFile = "2FWA9pVC1MjLKTzv_fight3.raw.json";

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
            // Each member has its combatantinfo, but the one of NoCombatantInfoFile.
            Assert.Equal(Path.GetFileName(path) == NoCombatantInfoFile ? 1 : 0, party.Members.Count(m => !m.HasCombatantInfo));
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
                Assert.True(m.MaxHealth > 0, $"{Path.GetFileName(path)}: {m.Name} has no health.");
                if (m.HasCombatantInfo) Assert.True(m.Stamina > 0 && m.Armor > 0, $"{Path.GetFileName(path)}: {m.Name} has no Stamina or Armor.");
            }
        }
    }

    [Fact]
    public void A_Player_With_No_Combatantinfo_Is_A_Member_With_The_Health_Of_Its_Hits()
    {
        // 2FWA9pVC1MjLKTzv fight 3 (Stormwatch): friendlyPlayers 5, 4, 2 and 1; combatantinfo of 2, 4 and 5 alone. Player 1,
        // Faeyurae the Mara, takes 228 hits.
        string path = Path.Combine(TestPaths.RepositoryRoot, "data", "fights", NoCombatantInfoFile);
        if (!File.Exists(path))
        {
            output.WriteLine($"No {path}.");
            return;
        }
        byte[] raw = File.ReadAllBytes(path);
        var party = FightParty.Read(raw);

        Assert.Equal([1, 2, 4, 5], party.Members.Select(m => m.ActorId));
        var mara = party.Members[0];
        Assert.Equal(("Faeyurae", "Mara", false, 0.0, 0.0), (mara.Name, mara.Hero, mara.HasCombatantInfo, mara.Armor, mara.Stamina));
        output.WriteLine($"Faeyurae's health {mara.MaxHealth}");
        Assert.True(mara.MaxHealth > GameHeroData.ByName("Mara")!.BaseHealth);

        // The party lines: three, Faeyurae's with the Stamina of its health and no armor key; the profile has no problem.
        int meiko = party.Members.Single(m => m.Hero == "Meiko").ActorId;
        var lines = PartyReader.FromFight(raw, meiko);
        Assert.Equal(3, lines.Count);
        var line = lines.Single(l => l.Name == "Faeyurae");
        Assert.Null(line.Armor);
        Assert.Equal(PartyReader.StaminaOf(mara, GameHeroData.ByName("Mara")!), line.Stamina);
        var character = new FellowshipSim.Core.Import.SimcProfile(new FellowshipSim.Core.Import.CharacterBuild { Hero = "Meiko", Name = "m", PrimaryStat = 200, Stamina = 500 }, "actions=auto_attack\n");
        var profile = FellowshipSim.Engine.SimProfile.FromFight(character, new FellowshipSim.Engine.SimSettings(10, 300, IncomingDamage: true), raw, meiko);
        string text = profile.Format();
        Assert.Empty(FellowshipSim.Engine.SimProfile.Problems(text));
        Assert.Equal(3, text.Split('\n').Count(l => l.StartsWith("party_member=")));
        Assert.Contains(text.Split('\n'), l => l.StartsWith("incoming_hit="));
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
