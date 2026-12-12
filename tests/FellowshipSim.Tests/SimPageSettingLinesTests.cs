using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Engine;
using FellowshipSim.Engine;
using FellowshipSim.Engine.Simc;
using FellowshipSim.UI.Build;
using FellowshipSim.UI.Pages;
using FellowshipSim.UI.Shared;

namespace FellowshipSim.Tests;

public class SimPageSettingLinesTests
{
    private const string Swing = "incoming_hit=swing,target=tank,school=physical,preset=EnemyPhysicalAutoAttack,amount=200,interval=1.5";

    private static SimPageState Page(string hero)
    {
        var state = new SimPageState { Threads = 1 };
        state.Editor = new BuildEditor(BuildEditor.NewBuild(hero));
        state.IncomingDamage = true;
        return state;
    }

    [Fact]
    public void A_Party_Of_No_Line_Is_Written_As_The_Standard_Partys_Lines_And_Reads_Back_As_Them()
    {
        var state = Page("Vigour");
        var text = state.LinesOf(SimPageState.PartyKeys);

        Assert.Equal(SimProfile.FormatParty(StandardParty.For(Role.Healer, "Vigour")).TrimEnd('\n'), text);
        state.UseLines(text, SimPageState.PartyKeys);
        Assert.Equal(StandardParty.For(Role.Healer, "Vigour"), state.Party);
    }

    [Fact]
    public void The_Pattern_Text_Sets_The_Lines_And_The_Scale_And_No_Line_Is_The_Default_List()
    {
        var state = Page("Helena");
        state.UseLines($"{Swing}\ndamage_scale=1.5", SimPageState.PatternKeys);

        Assert.Equal(PatternList.Custom, state.PatternList);
        Assert.Equal("swing", state.Pattern.Kinds.Single().Name);
        Assert.Equal(1.5, state.Pattern.Scale);
        Assert.Equal(["damage_scale=1.5", Swing], state.LinesOf(SimPageState.PatternKeys).Split('\n'));

        state.UseLines("", SimPageState.PatternKeys);
        Assert.Equal(DamagePattern.Default, state.Pattern);
    }

    [Fact]
    public void The_Incoming_Damage_Text_Sets_Its_Settings_And_A_Missing_Line_Is_The_Default()
    {
        var state = Page("Helena");
        state.UseLines("incoming_damage=true\ndeaths=false\nexternal_healing_interval=4", SimPageState.IncomingKeys);
        Assert.True(state.IncomingDamage);
        Assert.False(state.Deaths);
        Assert.Equal(4, state.ExternalHealingInterval);

        state.UseLines("incoming_damage=true", SimPageState.IncomingKeys);
        Assert.True(state.Deaths);
        Assert.Equal(ExternalHealing.DefaultInterval, state.ExternalHealingInterval);
    }

    [Fact]
    public void A_Party_Import_Sets_The_Party_Alone()
    {
        var state = Page("Vigour");
        var dungeon = state.Dungeon;
        var pattern = state.Pattern;
        var mode = state.Mode;
        var text = state.SimProfileText(state.Build, "") + "dungeon=Imported\ntime_limit=600\npull.1=/duration=40\npull.1+=/count=2,name=Imp,hit_points=5000\n"
            + "party_member=Gwen,hero=Helena,stamina=1200\nparty_member=Ada,hero=Ardeos\n" + Swing + "\n";

        var status = state.UseImportedParty(new ImportedProfile(text, null, true));

        Assert.Equal(MessageState.None, status);
        Assert.Equal(["Gwen", "Ada"], state.Party!.Select(m => m.Name));
        Assert.Equal(1200, state.Party![0].Stamina);
        Assert.Equal(dungeon, state.Dungeon);
        Assert.Equal(pattern, state.Pattern);
        Assert.Equal(mode, state.Mode);
    }

    [Fact]
    public void A_Party_Import_Of_No_Text_Is_Its_Problem_And_The_Page_Stays()
    {
        var state = Page("Vigour");

        var status = state.UseImportedParty(new ImportedProfile(null, "The fight has no party.", null));

        Assert.Equal(MessageKind.Error, status.Kind);
        Assert.Equal("The fight has no party.", status.Text);
        Assert.Null(state.Party);
    }

    [Fact]
    public void A_Line_Of_Another_Cards_Key_Is_A_Problem_Of_Its_Line()
    {
        var check = SimcLanguage.CheckLines($"{Swing}\ndeaths=false", SimPageState.PatternKeys)!;

        var problem = Assert.Single(check.Problems);
        Assert.Equal(2, problem.Line);
        Assert.Contains("deaths", problem.Problem);
        Assert.Contains(check.Tokens, t => t.Kind == Core.APL.AplTokenKind.Keyword && t.Start == 0 && t.Length == "incoming_hit".Length);
    }

    [Fact]
    public void A_Bad_Value_Is_A_Problem_Of_Its_Line()
    {
        var check = SimcLanguage.CheckLines("incoming_damage=maybe", SimPageState.IncomingKeys)!;

        Assert.Equal(1, Assert.Single(check.Problems).Line);
    }

    [Fact]
    public void A_Key_Completes_To_The_Cards_Keys_Alone()
    {
        var list = SimcLanguage.CompleteLines("deaths=false\n", "deaths=false\n".Length, always: true, SimPageState.IncomingKeys)!;

        Assert.Equal(["enemy_difficulty", "external_healing_interval", "incoming_damage"], list.Items.Select(i => i.Text).Order());
    }

    [Fact]
    public void A_Party_Line_Completes_Its_Keys_And_Hero_Names()
    {
        var text = "party_member=Tank\nhero=";
        var list = SimcLanguage.CompleteLines(text, text.Length, always: true, SimPageState.PartyKeys)!;

        Assert.Contains(list.Items, i => i.Text == "Helena");
        Assert.Contains(SimcLanguage.CompleteLines("party", 5, always: true, SimPageState.PartyKeys)!.Items, i => i.Text == "party_member");
    }
}
