using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Import;
using FellowshipSim.Engine;
using FellowshipSim.Engine.Replay;
using FellowshipSim.UI.Build;
using Xunit.Abstractions;

namespace FellowshipSim.Tests;

public class PartyTextTests(ITestOutputHelper output)
{
    private const string Lines = """
        party_member=Gwen
        role=tank
        hero=Helena
        primary_stat=1450
        stamina=1200
        armor=900.5
        crit_rating=410
        haste_rating=520
        expertise_rating=300
        spirit_rating=260

        party_member="Sam, the Bold"
        role=healer

        party_member=Ada
        hero=Rime
        armor=0
        """;

    private static SimcProfile Character(string hero = "Rime") => new(BuildEditor.NewBuild(hero), "actions=frost_bolt\n");

    private static SimProfile Profile(string party, string hero = "Rime") =>
        SimProfile.Parse(new SimProfile(Character(hero), new SimSettings(10, 60)).Format() + "\n" + party + "\n");

    [Fact]
    public void The_Lines_Text_Round_Trips()
    {
        var read = Profile(Lines);

        Assert.Equal(
        [
            new PartyMemberLine("Gwen", Role.Tank, "Helena", 1200, 900.5, PrimaryStat: 1450, CritRating: 410, HasteRating: 520, ExpertiseRating: 300,
                SpiritRating: 260),
            new PartyMemberLine("Sam, the Bold", Role.Healer),
            new PartyMemberLine("Ada", Hero: "Rime", Armor: 0),
        ], read.Settings.Party);
        Assert.Contains(SimProfile.Party, read.SettingKeys);
        var text = read.Format();
        Assert.Contains(Lines.ReplaceLineEndings("\n"), text.ReplaceLineEndings("\n"));
        Assert.Equal(text, SimProfile.Parse(text).Format());
        Assert.Equal(read.Settings.Party, SimProfile.Parse(text).Settings.Party);
    }

    [Fact]
    public void A_Members_Keys_Are_Its_Up_To_The_Next_Member_Among_The_Settings_And_The_Dungeon()
    {
        var text = "rime=\"x\"\nstamina=300\nparty_member=A\nrole=tank\ndungeon=Default\nstamina=900\nparty_member=B\niterations=5\npull.1=/duration=10\npull.1+=/count=1,name=Imp,hit_points=10,spirit_points=1\nparty_member=C\nrole=healer\ncrit_rating=50\n";
        var read = SimProfile.Parse(text);

        Assert.Equal([new PartyMemberLine("A", Role.Tank, Stamina: 900), new PartyMemberLine("B"), new PartyMemberLine("C", Role.Healer, CritRating: 50)],
            read.Settings.Party);
        Assert.Equal(300, read.Profile.Build.Stamina);
        Assert.Equal(5, read.Settings.Iterations);
        Assert.NotNull(read.Settings.Dungeon);
        Assert.Empty(SimProfile.Problems(text));
        Assert.False(SimProfile.IsCharacterLine("party_member=A"));
        Assert.True(SimProfile.IsPartyLine("party_member+=A"));
    }

    [Fact]
    public void The_One_Line_Form_Of_A_Saved_Profile_Reads_And_Writes_As_Blocks()
    {
        var read = Profile("party_member=Gwen,role=tank,hero=Helena,stamina=1200,armor=900.5\nparty_member=Ada,hero=Rime");

        Assert.Equal([new PartyMemberLine("Gwen", Role.Tank, "Helena", 1200, 900.5), new PartyMemberLine("Ada", Hero: "Rime")], read.Settings.Party);
        Assert.Contains("party_member=Gwen\nrole=tank\nhero=Helena\nstamina=1200\narmor=900.5\n\nparty_member=Ada\nhero=Rime\n", read.Format().ReplaceLineEndings("\n"));
        Assert.Equal("'role' is given twice", Assert.Single(SimProfile.Problems("rime=\"x\"\nparty_member=A,role=tank\nrole=dps")).Problem);
    }

    [Theory]
    [InlineData("hero=Helena\nparty_member=A", 2, SimProfile.MemberKeyProblem)]
    [InlineData("role=tank", 2, SimProfile.MemberKeyProblem)]
    [InlineData("party_member=A\ntalents=x", 3, SimProfile.HeroLineAfterPartyProblem)]
    [InlineData("party_member=A\nrime=\"y\"", 3, SimProfile.HeroLineAfterPartyProblem)]
    [InlineData("party_member=none\nrole=tank", 3, "'none' is a party of the hero alone and has no members' keys")]
    [InlineData("party_member=A\ndamage_taken=0.1/0.2/0.3", 3, PartyMemberLine.DamageTakenRoleProblem)]
    [InlineData("party_member=A\nhero=Rime\nstamina=1\nstamina=2", 5, "'stamina' is given twice")]
    public void A_Members_Key_Out_Of_Its_Block_Has_Its_Problem(string party, int line, string problem)
    {
        var found = Assert.Single(SimProfile.Problems("rime=\"x\"\n" + party));

        Assert.Equal(problem, found.Problem);
        Assert.Equal(line, found.Line);
    }

    [Fact]
    public void A_Tank_Role_Under_Its_Shares_Reads()
    {
        var member = SimProfile.Parse("rime=\"x\"\nparty_member=A\ndamage_taken=0.1/0.2/0.3\nrole=tank").Settings.Party!.Single();

        Assert.Equal(new DamageTakenShares(0.1, 0.2, 0.3), member.DamageTaken);
    }

    [Fact]
    public void A_Profile_With_No_Line_Has_No_Party()
    {
        var read = Profile("");

        Assert.Null(read.Settings.Party);
        Assert.DoesNotContain(SimProfile.Party, read.SettingKeys);
        Assert.DoesNotContain("party_member", read.Format());
    }

    [Theory]
    [InlineData("party_member=A,role=wizard", "'wizard' is not a role (tank, healer, dps)")]
    [InlineData("party_member=A,role=", "'' is not a role (tank, healer, dps)")]
    [InlineData("party_member=A,speed=3", "'speed' is not a party member key (role, hero, primary_stat, stamina, armor, crit_rating, haste_rating, expertise_rating, spirit_rating, damage_taken, sustain)")]
    [InlineData("party_member=A,stamina=-1", "'-1' is below 0")]
    [InlineData("party_member=A,armor=-0.5", "'-0.5' is below 0")]
    [InlineData("party_member=A,stamina=many", "'many' is not a number")]
    [InlineData("party_member=A,role=tank,role=healer", "'role' is given twice")]
    [InlineData("party_member=A,tank", "expected option=value, not 'tank'")]
    [InlineData("party_member=,role=tank", "a party member needs a name")]
    [InlineData("party_member=A\nparty_member=none", "'none' is a party of the hero alone and has no other members")]
    [InlineData("party_member=A\nparty_member=B\nparty_member=C\nparty_member=D\nparty_member=E", "a party has at most 4 members besides the hero")]
    public void A_Bad_Line_Has_Its_Problem(string party, string problem)
    {
        var problems = SimProfile.Problems("rime=\"x\"\n" + party);

        Assert.Single(problems);
        Assert.Equal(problem, problems[0].Problem);
        Assert.Equal(party.Split('\n').Length + 1, problems[0].Line);
    }

    [Fact]
    public void A_Hero_With_No_Record_Has_Its_Problem()
    {
        var problem = Assert.Single(SimProfile.Problems("rime=\"x\"\nparty_member=A,hero=Nobody"));

        Assert.Equal(2, problem.Line);
        Assert.StartsWith("'Nobody' is not a hero (", problem.Problem);
        foreach (var hero in GameHeroData.Heroes) Assert.Contains(hero.Name, problem.Problem);
    }

    [Fact]
    public void The_Party_Keys_Are_The_Keys_The_Block_Reads()
    {
        Assert.Equal(["role", "hero", .. SimcProfile.StatKeys, "damage_taken", "sustain"], PartyMemberLine.Keys);
        Assert.Equal(["role", "hero", "damage_taken", "sustain"], PartyMemberLine.MemberOnlyKeys);
        foreach (var key in PartyMemberLine.Keys)
        {
            Assert.DoesNotContain(SimProfile.Problems($"rime=\"x\"\nparty_member=A\n{key}=1"), p => p.Problem.Contains("is not a party member key", StringComparison.Ordinal));
        }
    }

    [Fact]
    public void A_Members_Stats_Default_To_The_Heros()
    {
        var hero = new Core.Engine.StatBlock { PrimaryStat = 900, CritRating = 10, HasteRating = 20, ExpertiseRating = 30, SpiritRating = 40 };
        var given = new PartyMemberLine("G", Role.Dps, "Rime", PrimaryStat: 1500, CritRating: 1, HasteRating: 2, ExpertiseRating: 3, SpiritRating: 4).Resolve(1000, 800, hero);
        var defaulted = new PartyMemberLine("D", Role.Dps, "Rime").Resolve(1000, 800, hero);

        Assert.Equal(1500.0, given.PrimaryStat);
        Assert.Equal(1.0, given.CritRating);
        Assert.Equal(2.0, given.HasteRating);
        Assert.Equal(3.0, given.ExpertiseRating);
        Assert.Equal(4.0, given.SpiritRating);
        Assert.Equal(900.0, defaulted.PrimaryStat);
        Assert.Equal(10.0, defaulted.CritRating);
        Assert.Equal(20.0, defaulted.HasteRating);
        Assert.Equal(30.0, defaulted.ExpertiseRating);
        Assert.Equal(40.0, defaulted.SpiritRating);
        var actor = new PartyActor(given, GameHeroData.ByName("Rime")!);
        Assert.Equal(1500.0, actor.Stats.PrimaryStat);
        Assert.Equal(1.0, actor.Stats.CritRating);
        Assert.Equal(2.0, actor.Stats.HasteRating);
        Assert.Equal(3.0, actor.Stats.ExpertiseRating);
        Assert.Equal(4.0, actor.Stats.SpiritRating);
    }

    [Fact]
    public void A_Member_Has_Each_Default()
    {
        PartyMemberSpec Resolve(string line) => SimProfile.Parse($"rime=\"x\"\n{line}").Settings.Party!.Single().Resolve(heroStamina: 1000, heroArmor: 800);

        Assert.Equal(new PartyMemberSpec("T", Role.Tank, "Helena", 1000, 800, TankMemberShares.Helena, Sustain: TankMemberShares.HelenaSustain), Resolve("party_member=T,role=tank"));
        Assert.Equal(new PartyMemberSpec("H", Role.Healer, "Vigour", 1000, 800), Resolve("party_member=H,role=healer"));
        Assert.Equal(new PartyMemberSpec("D", Role.Dps, "Elarion", 1000, 800, OwnDamageTaken: DpsMemberDamageTaken.For(GameHeroData.ByName("Elarion")), Sustain: DpsMemberDamageTaken.ElarionSustain), Resolve("party_member=D,role=dps"));
        Assert.Equal(new PartyMemberSpec("X", Role.Tank, "Xavian", 1000, 800, TankMemberShares.Xavian, Sustain: TankMemberShares.XavianSustain), Resolve("party_member=X,hero=xavian"));
        Assert.Equal(new PartyMemberSpec("A", Role.Healer, "Aeona", 1000, 800), Resolve("party_member=A,hero=Aeona"));
        Assert.Equal(new PartyMemberSpec("N", Role.Dps, "Elarion", 1000, 800, OwnDamageTaken: DpsMemberDamageTaken.For(GameHeroData.ByName("Elarion")), Sustain: DpsMemberDamageTaken.ElarionSustain), Resolve("party_member=N"));
        Assert.Equal(new PartyMemberSpec("S", Role.Dps, "Rime", 500, 0, OwnDamageTaken: DpsMemberDamageTaken.For(GameHeroData.ByName("Rime")), Sustain: DpsMemberDamageTaken.RimeSustain), Resolve("party_member=S,hero=Rime,stamina=500,armor=0"));
        Assert.Equal(new PartyMemberSpec("O", Role.Tank, "Rime", 1000, 800), Resolve("party_member=O,role=tank,hero=Rime"));
    }

    [Fact]
    public void The_Standard_Party_Heroes_Have_Their_Roles()
    {
        Assert.Equal(Role.Tank, GameHeroData.ByName(StandardParty.Tank)!.Role);
        Assert.Equal(Role.Healer, GameHeroData.ByName(StandardParty.Healer)!.Role);
        Assert.Equal(Role.Dps, GameHeroData.ByName(StandardParty.FirstDps)!.Role);
        Assert.Equal(Role.Dps, GameHeroData.ByName(StandardParty.SecondDps)!.Role);
        foreach (var role in Enum.GetValues<Role>()) Assert.Equal(role, GameHeroData.ByName(StandardParty.HeroOf(role))!.Role);
    }

    [Fact]
    public void The_Standard_Party_Of_A_Tank_Hero_Is_A_Healer_And_Two_Dps_Heroes()
    {
        var settings = new SimSettings(10, 60, IncomingDamage: true);

        var members = settings.PartyFor(Role.Tank, "Xavian");

        Assert.Equal(
        [
            new PartyMemberLine("Vigour", Role.Healer, "Vigour"),
            new PartyMemberLine("Elarion", Role.Dps, "Elarion"),
            new PartyMemberLine("Mara", Role.Dps, "Mara"),
        ], members);
    }

    [Fact]
    public void The_Standard_Party_Of_A_Healer_Hero_Is_A_Tank_And_Two_Dps_Heroes()
    {
        var members = new SimSettings(10, 60, IncomingDamage: true).PartyFor(Role.Healer, "Aeona");

        Assert.Equal(
        [
            new PartyMemberLine("Helena", Role.Tank, "Helena"),
            new PartyMemberLine("Elarion", Role.Dps, "Elarion"),
            new PartyMemberLine("Mara", Role.Dps, "Mara"),
        ], members);
    }

    [Fact]
    public void The_Standard_Party_Of_A_Dps_Hero_Is_A_Tank_A_Healer_And_A_Dps_Hero()
    {
        var settings = new SimSettings(10, 60, IncomingDamage: true);

        Assert.Equal(["Helena", "Vigour", "Elarion"], settings.PartyFor(Role.Dps, "Rime").Select(m => m.Name));
        Assert.Equal(["Helena", "Vigour", "Mara"], settings.PartyFor(Role.Dps, "Elarion").Select(m => m.Name));
    }

    [Fact]
    public void The_Standard_Party_Applies_To_A_Sim_With_Incoming_Damage_And_No_Line()
    {
        var off = Profile("incoming_damage=false", "Helena");
        var on = Profile("", "Helena");
        var line = new PartyMemberLine("Gwen", Role.Tank);

        Assert.Empty(off.Settings.PartyFor(Role.Tank, "Helena"));
        Assert.Empty(off.Settings.FightFor(off.Profile).Party);
        Assert.Equal(3, on.Settings.PartyFor(Role.Tank, "Helena").Count);
        Assert.Equal(["Vigour", "Elarion", "Mara"], on.Settings.FightFor(on.Profile).Party.Select(m => m.Hero));
        Assert.Equal([line], (on.Settings with { Party = [line] }).PartyFor(Role.Tank, "Helena"));
        Assert.Empty((on.Settings with { Party = [] }).PartyFor(Role.Tank, "Helena"));
    }

    [Fact]
    public void The_Standard_Party_Of_A_Tank_Hero_Takes_The_Heros_Stamina_And_Armor()
    {
        var profile = Character("Helena");
        var hero = HeroImporter.Import(profile.Build);

        var party = new SimSettings(10, 60, IncomingDamage: true).FightFor(profile).Party;

        Assert.Equal([Role.Healer, Role.Dps, Role.Dps], party.Select(m => m.Role));
        Assert.Equal(["Vigour", "Elarion", "Mara"], party.Select(m => m.Hero));
        Assert.All(party, m => Assert.Equal(hero.Stats.TotalStamina, m.Stamina));
        Assert.All(party, m => Assert.Equal(hero.Stats.Armor, m.Armor));
        Assert.True(hero.Stats.TotalStamina > 0);
    }

    [Fact]
    public void A_Party_Of_Two_Tanks_And_Two_Dps_Heroes_Has_Its_Members()
    {
        var read = Profile("party_member=Tom,hero=Meiko\nparty_member=Ada,hero=Ardeos\nparty_member=Bob,role=dps", "Helena");

        var party = read.Settings.FightFor(read.Profile).Party;

        Assert.Equal([Role.Tank, Role.Dps, Role.Dps], party.Select(m => m.Role));
        Assert.Equal(["Meiko", "Ardeos", "Elarion"], party.Select(m => m.Hero));
    }

    [Fact]
    public void A_Party_Can_Be_Four_Dps_Heroes_And_Has_No_Healer()
    {
        var read = Profile("party_member=A,hero=Mara\nparty_member=B,hero=Gunde\nparty_member=C,hero=Tariq\nparty_member=D,hero=Ardeos");

        Assert.Empty(SimProfile.Problems(read.Format()));
        Assert.All(read.Settings.FightFor(read.Profile).Party, m => Assert.Equal(Role.Dps, m.Role));
        Assert.Equal(4, read.Settings.Party!.Count);
    }

    [Fact]
    public void No_Member_Is_A_Party_Of_The_Hero_Alone()
    {
        var read = Profile("party_member=none\nincoming_damage=true", "Helena");

        Assert.True(read.Settings.IncomingDamage);
        Assert.NotNull(read.Settings.Party);
        Assert.Empty(read.Settings.Party);
        Assert.Contains(SimProfile.Party, read.SettingKeys);
        Assert.Contains("party_member=none", read.Format());
        Assert.Empty(SimProfile.Parse(read.Format()).Settings.Party!);
        Assert.Empty(read.Settings.PartyFor(Role.Tank, "Helena"));
        Assert.Empty(read.Settings.FightFor(read.Profile).Party);
    }

    [Fact]
    public void A_Quoted_None_Is_A_Member_Named_None()
    {
        var read = Profile("party_member=\"none\",role=tank");

        Assert.Equal("none", read.Settings.Party!.Single().Name);
        Assert.Equal("party_member=\"none\"\nrole=tank\n", read.Settings.Party!.Single().Format());
    }

    [Fact]
    public void The_Lines_Are_Part_Of_The_Sim_Settings_In_Json()
    {
        var settings = Profile(Lines).Settings;
        var json = System.Text.Json.JsonSerializer.Serialize(settings, System.Text.Json.JsonSerializerOptions.Web);

        var back = System.Text.Json.JsonSerializer.Deserialize<SimSettings>(json, System.Text.Json.JsonSerializerOptions.Web)!;

        Assert.Equal(settings.Party, back.Party);
    }

    [Fact]
    public void A_Sim_Of_A_Hero_Runs_With_Each_Party()
    {
        var engine = new LocalSimEngine();
        foreach (var party in new[] { "party_member=none", "party_member=T,role=tank,stamina=900\nparty_member=H,role=healer,armor=0", "" })
        {
            var read = Profile(party);
            var settings = read.Settings with { Iterations = 3, DegreeOfParallelism = 1 };
            var result = engine.SimulateAsync(read.Profile, settings).GetAwaiter().GetResult();
            Assert.Equal(3, result.Iterations);
        }
    }

    [Fact]
    public void The_Party_Of_1cAfr4DvZKzMqV76_Fight_10_For_Rime_Is_The_Other_Three_Players()
    {
        var path = Path.Combine(TestPaths.RepositoryRoot, "data", "fights", "1cAfr4DvZKzMqV76_fight10.raw.json");
        if (!File.Exists(path))
        {
            output.WriteLine($"No {path}.");
            return;
        }
        var raw = File.ReadAllBytes(path);
        var rime = FightParty.Read(raw).Members.Single(m => m.Hero == "Rime").ActorId;

        var byId = PartyReader.FromFight(raw, rime);
        var byName = PartyReader.FromFight(raw, "SWW");

        Assert.Equal(66, rime);
        Assert.Equal(byId, byName);
        Assert.Equal(
        [
            new PartyMemberLine("uugg", Role.Healer, "Vigour", 493, 754, PrimaryStat: 357, CritRating: 215, HasteRating: 260, ExpertiseRating: 118, SpiritRating: 43),
            new PartyMemberLine("CoachLuan", Role.Tank, "Xavian", 531, 1184, PrimaryStat: 305, CritRating: 160, HasteRating: 192, ExpertiseRating: 155, SpiritRating: 154),
            new PartyMemberLine("-玄-", Role.Dps, "Ardeos", 502, 549, PrimaryStat: 307, CritRating: 164, HasteRating: 243, ExpertiseRating: 94, SpiritRating: 151),
        ], byId);
        Assert.Equal(
            ["party_member=uugg\nrole=healer\nhero=Vigour\nprimary_stat=357\nstamina=493\narmor=754\ncrit_rating=215\nhaste_rating=260\nexpertise_rating=118\nspirit_rating=43\n"],
            byId.Take(1).Select(l => l.Format()));
        Assert.Throws<ArgumentException>(() => PartyReader.FromFight(raw, 1));
        Assert.Throws<ArgumentException>(() => PartyReader.FromFight(raw, "nobody"));
    }

    [Theory]
    [InlineData("D1fBhVPkwYKXWbpr_fight1.raw.json", "Desdinova", 40896)]
    [InlineData("D1fBhVPkwYKXWbpr_fight1.raw.json", "XCC", 28746)]
    [InlineData("xkGbdm8aNDwTcgjF_fight17.raw.json", "Kerdead", 53717)]
    public void A_Members_Line_Has_The_Stamina_Of_Its_Combatantinfo_Health(string file, string name, double health)
    {
        var path = Path.Combine(TestPaths.RepositoryRoot, "data", "fights", file);
        if (!File.Exists(path))
        {
            output.WriteLine($"No {path}.");
            return;
        }
        var raw = File.ReadAllBytes(path);
        var members = FightParty.Read(raw).Members;
        var other = members.First(m => m.Name != name);
        var line = PartyReader.FromFight(raw, other.ActorId).Single(l => l.Name == name);
        var spec = line.Resolve(0, 0);
        var record = GameHeroData.ByName(spec.Hero)!;
        var max = new PartyActor(spec, record).Stats.MaxHealth;

        Assert.Equal(health, members.Single(m => m.Name == name).MaxHealth);
        Assert.InRange(max, health - record.StaminaToMaxHealthMultiplier, health + record.StaminaToMaxHealthMultiplier);
    }

    [Fact]
    public void Every_Logged_Members_Line_Has_Its_Health_Within_One_Percent()
    {
        var files = WholeFightFiles.All();
        if (files.Count == 0) output.WriteLine("No whole-fight files in data/fights.");
        var within = 0;
        var outside = 0;
        var noHealth = 0;
        foreach (var path in files)
        {
            var raw = File.ReadAllBytes(path);
            var members = FightParty.Read(raw).Members;
            if (members.Count < 2) continue;
            foreach (var member in members)
            {
                var other = members.First(m => m != member);
                var spec = PartyReader.FromFight(raw, other.ActorId).Single(l => l.Name == member.Name).Resolve(0, 0);
                if (member.MaxHealth <= 0)
                {
                    noHealth++;
                    continue;
                }
                var max = new PartyActor(spec, GameHeroData.ByName(spec.Hero)!).Stats.MaxHealth;
                if (Math.Abs(max / member.MaxHealth - 1) <= 0.01) within++;
                else
                {
                    outside++;
                    output.WriteLine($"{Path.GetFileName(path)} {member.Name}: {max:F0} against {member.MaxHealth:F0}");
                }
            }
        }
        output.WriteLine($"{within} members within 1% of their health, {outside} outside, {noHealth} with no health");
        Assert.Equal(0, outside);
    }

    [Fact]
    public void The_Profile_Of_An_Imported_Fight_Has_The_Dungeon_And_The_Party()
    {
        var path = Path.Combine(TestPaths.RepositoryRoot, "data", "fights", "6MzG2Ffjq1Hb7ZcL_fight6.raw.json");
        if (!File.Exists(path))
        {
            output.WriteLine($"No {path}.");
            return;
        }
        var raw = File.ReadAllBytes(path);

        var imported = SimProfile.FromFight(Character(), new SimSettings(100, 300), raw, playerId: 1);
        var read = SimProfile.Parse(imported.Format());

        Assert.Equal(3, read.Settings.Party!.Count);
        Assert.Equal(imported.Settings.Party, read.Settings.Party);
        using var document = WholeFight.ToDungeonFight(raw);
        Assert.Equal(DungeonReader.FromFight(document.RootElement).Format(), read.Settings.Dungeon!.Format());
        Assert.Empty(SimProfile.Problems(imported.Format()));
    }

    [Fact]
    public void Every_Whole_Fight_File_Has_A_Party_Line_For_Each_Other_Player()
    {
        var files = WholeFightFiles.All();
        if (files.Count == 0) output.WriteLine("No whole-fight files in data/fights.");
        foreach (var path in files)
        {
            var raw = File.ReadAllBytes(path);
            var members = FightParty.Read(raw).Members;
            foreach (var player in members)
            {
                var lines = PartyReader.FromFight(raw, player.ActorId);
                Assert.Equal(members.Where(m => m != player).Select(m => m.Name), lines.Select(l => l.Name));
                Assert.Equal(lines, SimProfile.Parse("rime=\"x\"\n" + SimProfile.FormatParty(lines)).Settings.Party);
                foreach (var (line, logged) in lines.Zip(members.Where(m => m != player)))
                {
                    if (!logged.HasCombatantInfo) continue;
                    Assert.True(line.PrimaryStat > 0, $"{line.Name} has no primary stat");
                    Assert.Equal(logged.CritRating, line.CritRating);
                    Assert.Equal(logged.HasteRating, line.HasteRating);
                    Assert.Equal(logged.ExpertiseRating, line.ExpertiseRating);
                    Assert.Equal(logged.SpiritRating, line.SpiritRating);
                }
            }
        }
    }
}
