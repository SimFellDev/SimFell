using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Engine;
using FellowshipSim.Engine;
using FellowshipSim.UI.Build;
using FellowshipSim.UI.Pages;

namespace FellowshipSim.Tests;

/// <summary>The Sim page's damage pattern editor: its three lists, its rows of incoming_hit lines and each row's problem.</summary>
public class SimPagePatternEditorTests
{
    private const string ActionList = "actions=auto_attack\n";

    private const string Swing = "incoming_hit=swing,target=tank,school=physical,preset=EnemyPhysicalAutoAttack,amount=200,interval=1.5";
    private const string Volley = "incoming_hit=volley,target=random,count=2,school=physical,preset=EnemyPhysicalArea,amount=200,interval=20,first=4,burst=3,burst_gap=1,phase=trash,spread=0.4";
    private const string Dot = "incoming_hit=dot,target=not_tank,school=physical,preset=EnemyPhysicalOT,amount=67.2,interval=23.048,period=1.2,duration=5,interval_spread=0.1";

    private static SimPageState Page(string hero)
    {
        var state = new SimPageState { Threads = 1 };
        state.Editor = new BuildEditor(BuildEditor.NewBuild(hero));
        state.IncomingDamage = true;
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

    private static IReadOnlyList<string> HitLines(string text) => [.. Lines(text).Where(SimProfile.IsIncomingHitLine)];

    [Theory]
    [InlineData("Helena")]
    [InlineData("Vigour")]
    public void A_Pasted_Profiles_Lines_Fill_The_Rows_And_The_Rows_Write_The_Same_Lines(string hero)
    {
        var state = Reload(Text(Page(hero)) + $"{Swing}\n{Volley}\n{Dot}\n");
        Assert.Equal(PatternList.Custom, state.PatternList);
        Assert.Equal(["swing", "volley", "dot"], state.Pattern.Kinds.Select(k => k.Name));
        Assert.Equal([Swing, Volley, Dot], state.Pattern.Kinds.Select(IncomingHitLine.Format));
        Assert.Equal([Swing, Volley, Dot], HitLines(Text(state)));
        Assert.All(state.Pattern.Kinds, k => Assert.Null(SimPageState.HitProblem(k)));
        Assert.Equal(Text(state), Text(Reload(Text(state))));
    }

    [Fact]
    public void The_Three_Lists_Write_No_Line_Each_Default_Line_And_None()
    {
        var state = Page("Vigour");
        Assert.Equal(PatternList.Default, state.PatternList);
        Assert.Empty(HitLines(Text(state)));

        // Edit copies the default list into the profile as its lines.
        state.SetPatternList(PatternList.Custom);
        Assert.Equal(PatternList.Custom, state.PatternList);
        Assert.Equal(DamagePattern.DefaultHits.Select(IncomingHitLine.Format), HitLines(Text(state)));
        Assert.Equal(14, HitLines(Text(state)).Count);

        state.SetPatternList(PatternList.None);
        Assert.Equal(["incoming_hit=none"], HitLines(Text(state)));
        Assert.Equal(PatternList.None, Reload(Text(state)).PatternList);

        state.SetPatternList(PatternList.Default);
        Assert.Empty(HitLines(Text(state)));
        Assert.Equal(PatternList.Default, Reload(Text(state)).PatternList);
    }

    [Fact]
    public void A_Custom_List_Keeps_Its_Own_Lines_When_Picked_Again()
    {
        var state = Reload(Text(Page("Helena")) + $"{Swing}\n");
        state.SetPatternList(PatternList.Custom);
        Assert.Equal([Swing], HitLines(Text(state)));
    }

    [Fact]
    public void Add_Takes_The_Default_Lists_First_Line_Of_The_Target()
    {
        var state = Reload(Text(Page("Vigour")) + $"{Swing}\n");
        state.AddHit(IncomingHitTarget.All);
        state.AddHit(IncomingHitTarget.NotTank);
        // The default list has no random line: a random hit has the values of its first not_tank line.
        state.AddHit(IncomingHitTarget.Random);
        var kinds = state.Pattern.Kinds;
        Assert.Equal(4, kinds.Count);
        var all = DamagePattern.DefaultHits.First(k => k.Target == IncomingHitTarget.All);
        var notTank = DamagePattern.DefaultHits.First(k => k.Target == IncomingHitTarget.NotTank);
        Assert.Equal(IncomingHitLine.Format(all), IncomingHitLine.Format(kinds[1]));
        Assert.Equal(IncomingHitLine.Format(notTank), IncomingHitLine.Format(kinds[2]));
        Assert.Equal(IncomingHitLine.Format(notTank with { Target = IncomingHitTarget.Random }), IncomingHitLine.Format(kinds[3]));
        Assert.Empty(SimProfile.Problems(Text(state)));
    }

    [Fact]
    public void Remove_And_Move_Change_The_Lines_And_No_Line_Left_Is_None()
    {
        var state = Reload(Text(Page("Vigour")) + $"{Swing}\n{Volley}\n{Dot}\n");
        state.MoveHit(2, 0);
        Assert.Equal([Dot, Swing, Volley], HitLines(Text(state)));
        state.MoveHit(0, 1);
        Assert.Equal([Swing, Dot, Volley], HitLines(Text(state)));
        state.RemoveHit(1);
        Assert.Equal([Swing, Volley], HitLines(Text(state)));
        state.RemoveHit(0);
        state.RemoveHit(0);
        Assert.Equal(PatternList.None, state.PatternList);
        Assert.Equal(["incoming_hit=none"], HitLines(Text(state)));
    }

    [Fact]
    public void A_Field_Edit_Writes_The_Line()
    {
        var state = Reload(Text(Page("Helena")) + $"{Swing}\n");
        var swing = state.Pattern.Kinds[0];
        state.SetHit(0, swing with { Target = IncomingHitTarget.NotTank, Count = 3, School = DamageSchool.Magic, Preset = "EnemyMagicalDirect" });
        state.SetHit(0, state.Pattern.Kinds[0] with { Burst = 2, BurstGap = 0.5, First = 3, Period = 1, Duration = 4, Phase = IncomingHitPhase.Boss });
        state.SetHit(0, state.Pattern.Kinds[0] with { Name = "bolt", Amount = 150, Interval = 9, Spread = 0.3, IntervalSpread = 0.6 });
        Assert.Equal(["incoming_hit=bolt,target=not_tank,count=3,school=magic,preset=EnemyMagicalDirect,amount=150,interval=9,first=3,burst=2,burst_gap=0.5,period=1,duration=4,phase=boss,spread=0.3,interval_spread=0.6"],
            HitLines(Text(state)));
        Assert.Empty(SimProfile.Problems(Text(state)));
        Assert.Equal(state.Pattern, Reload(Text(state)).Pattern);
    }

    [Fact]
    public void The_Interval_Sigma_Field_Writes_Its_Key_And_Beside_An_Interval_Spread_Is_The_Rows_Problem()
    {
        var state = Reload(Text(Page("Vigour")) + $"{Swing}\n");
        state.SetHit(0, state.Pattern.Kinds[0] with { IntervalSigma = 1.27 });
        Assert.Equal([Swing + ",interval_sigma=1.27"], HitLines(Text(state)));
        Assert.Null(SimPageState.HitProblem(state.Pattern.Kinds[0]));
        Assert.Equal(state.Pattern, Reload(Text(state)).Pattern);
        Assert.Equal(IncomingHitLine.IntervalShapeProblem, SimPageState.HitProblem(state.Pattern.Kinds[0] with { IntervalSpread = 0.5 }));
        Assert.Equal("'4' is not an interval sigma from 0 to 3", SimPageState.HitProblem(state.Pattern.Kinds[0] with { IntervalSigma = 4 }));
        // The default list's rows carry the reader's interval sigmas.
        var edited = Page("Vigour");
        edited.SetPatternList(PatternList.Custom);
        Assert.Equal(DamagePattern.DefaultHits.Select(k => k.IntervalSigma), edited.Pattern.Kinds.Select(k => k.IntervalSigma));
        Assert.Equal(DamagePattern.DefaultHits.Select(IncomingHitLine.Format), HitLines(Text(edited)));
    }

    [Fact]
    public void A_Rows_Problem_Is_The_Problem_Of_Its_Line()
    {
        var swing = IncomingHitLine.Parse(Swing[(SimProfile.IncomingHit.Length + 1)..]);
        Assert.Null(SimPageState.HitProblem(swing));
        Assert.Equal("'0' is not a number of seconds above 0", SimPageState.HitProblem(swing with { Interval = 0 }));
        Assert.Equal("'-5' is below 0", SimPageState.HitProblem(swing with { Amount = -5 }));
        Assert.Equal(IncomingHitLine.PeriodProblem, SimPageState.HitProblem(swing with { Period = 1 }));
        Assert.Equal(IncomingHitLine.CountTargetProblem, SimPageState.HitProblem(swing with { Count = 2 }));
        Assert.Equal("an incoming hit needs a name", SimPageState.HitProblem(swing with { Name = "" }));
        Assert.Equal("'3' is not a spread from 0 to 2", SimPageState.HitProblem(swing with { Spread = 3 }));
        Assert.NotNull(SimPageState.HitProblem(swing with { Name = "a,b" }));
        Assert.NotNull(SimPageState.HitProblem(swing with { Name = "a=b" }));

        // The page's profile has the same problem on the row's line, and a sim's run refuses it.
        var state = Reload(Text(Page("Vigour")) + $"{Swing}\n");
        state.SetHit(0, swing with { Interval = 0 });
        string text = Text(state);
        var problem = Assert.Single(SimProfile.Problems(text));
        Assert.Contains("'0' is not a number of seconds above 0", problem.Problem);
        Assert.ThrowsAny<FormatException>(() => SimProfile.Parse(text));
    }

    [Fact]
    public void A_Target_Of_Tank_Or_All_Has_A_Count_Of_One()
    {
        // The row's target select sets the count to 1 for tank and all; a count above 1 there is the line's problem.
        var volley = IncomingHitLine.Parse(Volley[(SimProfile.IncomingHit.Length + 1)..]);
        Assert.Equal(2, volley.Count);
        Assert.Equal(IncomingHitLine.CountTargetProblem, SimPageState.HitProblem(volley with { Target = IncomingHitTarget.All }));
        Assert.Null(SimPageState.HitProblem(volley with { Target = IncomingHitTarget.All, Count = 1 }));
    }

    [Fact]
    public void A_Dps_Heros_Page_Has_No_Pattern_Editor_And_No_Fight_Import()
    {
        var dps = Page("Rime");
        // IncomingDamageCards, with the Damage pattern card and its import, show for HasIncomingDamageFields alone, and the
        // Dungeon card keeps its log link while IncomingDamageOn is false (ModesTab).
        Assert.False(dps.HasIncomingDamageFields);
        Assert.False(dps.IncomingDamageOn);
        dps.SetPatternList(PatternList.Custom);
        Assert.Empty(HitLines(Text(dps)));
        Assert.Empty(SimProfile.Problems(Text(dps)));
    }
}
