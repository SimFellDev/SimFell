using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Dungeons;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Import;
using FellowshipSim.Engine;
using FellowshipSim.UI.Build;
using FellowshipSim.UI.Pages;

namespace FellowshipSim.Tests;

/// <summary>The Sim page's fields of incoming damage, the party, a tank's enemy, the external healing interval and the damage pattern.</summary>
public class SimPageIncomingDamageTests
{
    private const string ActionList = "actions=auto_attack\n";

    private static SimPageState Page(string hero, bool incomingDamage = true)
    {
        var state = new SimPageState { Threads = 1 };
        state.Editor = new BuildEditor(BuildEditor.NewBuild(hero));
        state.IncomingDamage = incomingDamage;
        return state;
    }

    private static string Text(SimPageState state) => state.SimProfileText(state.Build, ActionList);

    private static SimPageState Reload(string text)
    {
        var state = new SimPageState { Threads = 1 };
        Assert.True(state.LoadSim(text));
        return state;
    }

    private static IReadOnlyList<string> Lines(string text) => [.. text.Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0)];

    [Fact]
    public void The_Switch_Is_On_For_A_Tank_And_A_Healer_With_The_Setting_And_Never_For_A_Dps_Hero()
    {
        foreach (string hero in new[] { "Helena", "Vigour" })
        {
            var state = Page(hero);
            Assert.True(state.HasIncomingDamageFields, hero);
            Assert.True(state.IncomingDamageOn, hero);
            Assert.Contains("incoming_damage=true", Lines(Text(state)));
            state.IncomingDamage = false;
            Assert.False(state.IncomingDamageOn, hero);
            Assert.DoesNotContain(Lines(Text(state)), l => l.StartsWith("incoming_damage"));
        }

        // A DPS hero's page has no switch, and its profile has no line even with the setting held from a tank's page.
        var dps = Page("Rime");
        Assert.False(dps.HasIncomingDamageFields);
        Assert.False(dps.IncomingDamageOn);
        Assert.Empty(SimProfile.Problems(Text(dps)));
        Assert.DoesNotContain(Lines(Text(dps)), l => l.StartsWith("incoming_damage"));
    }

    [Fact]
    public void A_Profile_With_No_Incoming_Damage_Line_Has_The_Switch_Off()
    {
        var state = Reload(Text(Page("Helena", incomingDamage: false)));
        Assert.False(state.IncomingDamage);
        Assert.True(state.Deaths);
        Assert.Null(state.Party);
        Assert.Equal(EnemySource.TankingDummy, state.EnemySource);
    }

    [Fact]
    public void A_Dps_Hero_Profile_With_No_Incoming_Damage_Setting_Is_The_Text_Of_The_Page_Without_Them()
    {
        var state = Page("Rime", incomingDamage: false);
        string text = Text(state);
        string[] keys = [.. SimProfile.SettingNames.Where(k => k is "incoming_damage" or "deaths" or "enemy" or "enemy_difficulty" or "external_healing_interval"), SimProfile.Party,
            .. SimProfile.PatternSettingNames];
        Assert.DoesNotContain(Lines(text), l => keys.Contains(SimProfile.KeyOf(l)));
    }

    [Fact]
    public void Deaths_Writes_The_Line_Of_The_Switch_Off_And_Reads_It_Back()
    {
        var state = Page("Helena");
        Assert.DoesNotContain(Lines(Text(state)), l => l.StartsWith("deaths"));
        state.Deaths = false;
        string text = Text(state);
        Assert.Contains("deaths=false", Lines(text));
        Assert.False(Reload(text).Deaths);
        Assert.Equal(text, Text(Reload(text)));
    }

    [Fact]
    public void The_External_Healing_Interval_Round_Trips()
    {
        var state = Page("Helena");
        state.ExternalHealingInterval = 0.4;
        string text = Text(state);
        Assert.Contains("external_healing_interval=0.4", Lines(text));
        var back = Reload(text);
        Assert.Equal(0.4, back.ExternalHealingInterval);
        Assert.Equal(text, Text(back));

        state.ExternalHealingInterval = ExternalHealing.DefaultInterval;
        Assert.DoesNotContain(Lines(Text(state)), l => l.StartsWith("external_healing_interval"));
    }

    [Fact]
    public void The_Tanking_Dummy_Source_Writes_No_Enemy_Line()
    {
        var state = Page("Helena");
        state.EnemyDifficulty = 35;
        string text = Text(state);
        Assert.DoesNotContain(Lines(text), l => l.StartsWith("enemy="));
        Assert.Contains("enemy_difficulty=35", Lines(text));
        var back = Reload(text);
        Assert.Equal(EnemySource.TankingDummy, back.EnemySource);
        Assert.Equal(35, back.EnemyDifficulty);
        Assert.Equal(text, Text(back));
    }

    [Fact]
    public void The_Creature_Source_Writes_The_Creatures_Id()
    {
        var state = Page("Helena");
        state.SetEnemySource(EnemySource.Creature);
        // A creature, and the name two creatures have, picked by ID.
        var shared = GameCreatures.All.GroupBy(c => c.Name).First(g => g.Count() > 1).Last();
        state.EnemyCreature = shared.Id;
        string text = Text(state);
        Assert.Contains($"enemy={shared.Id}", Lines(text));
        var back = Reload(text);
        Assert.Equal(EnemySource.Creature, back.EnemySource);
        Assert.Equal(shared.Id, back.EnemyCreature);
        Assert.Equal(text, Text(back));
    }

    [Fact]
    public void The_Creature_Source_Starts_With_A_Creature()
    {
        var state = Page("Helena");
        state.SetEnemySource(EnemySource.Creature);
        Assert.NotNull(state.EnemyCreature);
        Assert.NotNull(GameCreatures.ById(state.EnemyCreature!.Value));
        Assert.Empty(SimProfile.Problems(Text(state)));
    }

    [Fact]
    public void The_Damage_Pattern_Source_Writes_Enemy_Pattern_And_The_Tank_Settings()
    {
        var state = Page("Helena");
        state.SetEnemySource(EnemySource.Pattern);
        state.EnemyDifficulty = 35;
        state.Pattern = state.Pattern with { AutoAttack = 200, MagicHitInterval = 3, Scale = 1.5 };
        string text = Text(state);
        var lines = Lines(text);
        Assert.Contains("enemy=pattern", lines);
        Assert.Contains("auto_attack=200", lines);
        Assert.Contains("magic_hit_interval=3", lines);
        Assert.Contains("damage_scale=1.5", lines);
        Assert.Empty(SimProfile.Problems(text));
        var back = Reload(text);
        Assert.Equal(EnemySource.Pattern, back.EnemySource);
        Assert.Equal(state.Pattern, back.Pattern);
        Assert.Equal(text, Text(back));
    }

    [Fact]
    public void A_Tanks_Pattern_Settings_Need_The_Pattern_Source()
    {
        var state = Page("Helena");
        state.Pattern = state.Pattern with { AutoAttack = 200, Scale = 2 };
        string text = Text(state);
        Assert.Empty(SimProfile.Problems(text));
        Assert.DoesNotContain(Lines(text), l => l.StartsWith("auto_attack"));
        // The scale is of both patterns.
        Assert.Contains("damage_scale=2", Lines(text));
        // The page keeps the amount for when the pattern is the source.
        state.SetEnemySource(EnemySource.Pattern);
        Assert.Contains("auto_attack=200", Lines(Text(state)));
    }

    [Fact]
    public void A_Healers_Damage_Pattern_Round_Trips_And_Leaves_Out_A_Tanks_Settings()
    {
        var state = Page("Vigour");
        state.Pattern = state.Pattern with { TankHit = 0.1, PartyPulseInterval = 5, MemberHit = 0.3, AutoAttack = 999 };
        string text = Text(state);
        var lines = Lines(text);
        Assert.Contains("tank_hit=0.1", lines);
        Assert.Contains("party_pulse_interval=5", lines);
        Assert.Contains("member_hit=0.3", lines);
        Assert.DoesNotContain(lines, l => l.StartsWith("auto_attack"));
        Assert.Empty(SimProfile.Problems(text));
        var back = Reload(text);
        Assert.Equal(0.1, back.Pattern.TankHit);
        Assert.Equal(5, back.Pattern.PartyPulseInterval);
        Assert.Equal(0.3, back.Pattern.MemberHit);
    }

    [Fact]
    public void A_Dungeon_Fight_Writes_No_Pattern_Line()
    {
        var state = Page("Vigour");
        state.Pattern = state.Pattern with { TankHit = 0.1 };
        state.Mode = SimMode.Dungeon;
        string text = Text(state);
        Assert.DoesNotContain(Lines(text), l => l.StartsWith("tank_hit"));
        Assert.Empty(SimProfile.Problems(text));
    }

    [Fact]
    public void A_Party_Writes_A_Line_For_Each_Member_And_Reads_Them_Back()
    {
        var state = Page("Helena");
        // The standard party of a tank: a healer and two DPS heroes.
        Assert.Equal(StandardParty.For(Role.Tank, "Helena"), state.PartyMembers);
        Assert.DoesNotContain(Lines(Text(state)), l => l.StartsWith("party_member"));

        state.UseStandardParty();
        state.SetMember(0, state.PartyMembers[0] with { Name = "Mender", Stamina = 1200, Armor = 800 });
        state.AddMember();
        state.SetMember(3, state.PartyMembers[3] with { Role = Role.Tank, Hero = "Xavian" });
        string text = Text(state);
        Assert.Equal(4, Lines(text).Count(l => l.StartsWith("party_member=")));
        Assert.Contains("party_member=Mender,role=healer,hero=Vigour,stamina=1200,armor=800", Lines(text));
        var back = Reload(text);
        Assert.Equal(state.PartyMembers, back.PartyMembers);
        Assert.Equal(text, Text(back));
    }

    [Fact]
    public void A_Tank_Members_Damage_Taken_Shares_Round_Trip_And_Go_With_The_Role()
    {
        var state = Page("Vigour");
        state.UseStandardParty();
        // Vigour's standard party has the tank Helena, whose default shares are her hero's.
        var tank = state.PartyMembers[0];
        Assert.Equal(Role.Tank, SimPageState.MemberRole(tank));
        Assert.Equal(TankMemberShares.Helena, SimPageState.MemberShares(tank));

        var shares = new DamageTakenShares(0.1, 0.2, 0.3);
        state.SetMember(0, tank with { DamageTaken = shares });
        string text = Text(state);
        Assert.Contains($"party_member={tank.Name},role=tank,hero=Helena,damage_taken=0.1/0.2/0.3", Lines(text));
        Assert.Equal(shares, Reload(text).PartyMembers[0].DamageTaken);

        // A member that is no tank has no shares, and its line has no problem.
        state.SetMember(0, state.PartyMembers[0] with { Role = Role.Dps });
        Assert.Null(state.PartyMembers[0].DamageTaken);
        Assert.Empty(SimProfile.Problems(Text(state)));
    }

    [Fact]
    public void Removing_Every_Member_Is_The_Party_Of_The_Hero_Alone()
    {
        var state = Page("Helena");
        while (state.PartyMembers.Count > 0) state.RemoveMember(0);
        string text = Text(state);
        Assert.Contains("party_member=none", Lines(text));
        Assert.Empty(Reload(text).PartyMembers);
    }

    [Fact]
    public void A_Party_Has_At_Most_The_Most_Members()
    {
        var state = Page("Helena");
        for (int i = 0; i < PartyMemberLine.MaxMembers + 2; i++) state.AddMember();
        Assert.Equal(PartyMemberLine.MaxMembers, state.PartyMembers.Count);
        Assert.Empty(SimProfile.Problems(Text(state)));
    }

    [Fact]
    public void A_Setting_The_Page_Has_No_Field_For_Stays_In_The_Text()
    {
        // A DPS hero's page has no field of any incoming damage setting; the spreads have a field on no page.
        string source = Text(Page("Rime", incomingDamage: false))
            + "enemy_difficulty=35\nexternal_healing_interval=0.5\ndamage_spread=0.5\ndamage_interval_spread=0.1\nparty_member=Tom,role=healer\n";
        var state = Reload(source);
        var lines = Lines(Text(state));
        Assert.Contains("enemy_difficulty=35", lines);
        Assert.Contains("external_healing_interval=0.5", lines);
        Assert.Contains("damage_spread=0.5", lines);
        Assert.Contains("damage_interval_spread=0.1", lines);
        Assert.Contains("party_member=Tom,role=healer", lines);

        // The spreads of a tank's and a healer's page too.
        foreach (string hero in new[] { "Helena", "Vigour" })
        {
            var page = Page(hero);
            page.Pattern = page.Pattern with { Spread = 0.5, IntervalSpread = 0.1 };
            var back = Reload(Text(page));
            Assert.Equal(0.5, back.Pattern.Spread);
            Assert.Equal(0.1, back.Pattern.IntervalSpread);
        }
    }

    [Fact]
    public void A_Compare_Build_Of_Another_Role_Writes_No_Line_Of_The_Pages_Role()
    {
        var state = Page("Helena");
        state.SetEnemySource(EnemySource.Pattern);
        var rime = BuildEditor.NewBuild("Rime");
        string text = state.SimProfileText(rime, ActionList);
        Assert.Empty(SimProfile.Problems(text));
        Assert.DoesNotContain(Lines(text), l => l.StartsWith("incoming_damage"));
        Assert.DoesNotContain(Lines(text), l => l.StartsWith("auto_attack"));
    }

    [Fact]
    public void A_Sims_Whole_Profile_Replaces_The_Pages_Incoming_Damage_Settings_With_Its_Defaults()
    {
        var state = Page("Helena");
        state.Deaths = false;
        state.SetEnemySource(EnemySource.Pattern);
        state.UseStandardParty();
        state.ExternalHealingInterval = 0.9;
        Assert.True(state.LoadSim(Text(Page("Helena", incomingDamage: false))));
        Assert.False(state.IncomingDamage);
        Assert.True(state.Deaths);
        Assert.Equal(EnemySource.TankingDummy, state.EnemySource);
        Assert.Null(state.Party);
        Assert.Equal(ExternalHealing.DefaultInterval, state.ExternalHealingInterval);
    }

    [Fact]
    public void A_Character_Profile_Leaves_The_Incoming_Damage_Settings()
    {
        var state = Page("Helena");
        state.Deaths = false;
        state.UseStandardParty();
        string before = Text(state);
        state.ProfileText = new SimcProfile(state.Build, ActionList).Format();
        state.ImportProfile();
        Assert.Equal(before, Text(state));
    }

    [Fact]
    public void The_Unmitigated_Amount_Is_The_Base_Amount_Times_The_Scale_And_The_Difficultys_Damage()
    {
        // The card shows this product: BeginTank's amount before the hit's spread and the enemy's damage scale.
        var level = DifficultyScaling.WithDifficulty(47)!;
        var pattern = DamagePattern.Default with { Scale = 2 };
        Assert.Equal(pattern.AutoAttack * 2 * level.Damage, pattern.AutoAttack * pattern.Scale * level.Damage);
        Assert.Equal(175.45, level.Damage, 2);
    }
}
