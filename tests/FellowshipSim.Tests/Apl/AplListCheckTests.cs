using FellowshipSim.Core;
using FellowshipSim.Core.APL;

namespace FellowshipSim.Tests.Apl;

public class AplListCheckTests
{
    private static readonly AplVocabulary Rime = AplVocabulary.For("Rime");

    private readonly record struct TokenText(string Text, AplTokenKind Kind, string? Problem);

    private static TokenText[] Tokens(string text, AplExpressionCheck check) =>
        check.Tokens.Select(t => new TokenText(text.Substring(t.Start, t.Length), t.Kind, t.Problem)).ToArray();

    [Fact]
    public void Each_Part_Of_A_Line_Has_Its_Kind()
    {
        const string text = "# opener\nactions+=/ice_comet,target_if=min:debuff.bursting_ice.remains,if=worb>=3\r\nactions.aoe+=/frost_bolt\nactions+=/run_action_list,name=aoe\n";
        var check = Rime.CheckList(text);

        Assert.Null(check.Error);
        Assert.Equal(
            [
                new TokenText("# opener", AplTokenKind.Comment, null),
                new TokenText("actions", AplTokenKind.List, null),
                new TokenText("ice_comet", AplTokenKind.Cooldown, null),
                new TokenText("target_if", AplTokenKind.Keyword, null),
                new TokenText("min", AplTokenKind.Keyword, null),
                new TokenText("debuff.bursting_ice.remains", AplTokenKind.Debuff, null),
                new TokenText("if", AplTokenKind.Keyword, null),
                new TokenText("worb", AplTokenKind.Resource, null),
                new TokenText(">=", AplTokenKind.Operator, null),
                new TokenText("3", AplTokenKind.Number, null),
                new TokenText("actions.aoe", AplTokenKind.List, null),
                new TokenText("frost_bolt", AplTokenKind.Cooldown, null),
                new TokenText("actions", AplTokenKind.List, null),
                new TokenText("run_action_list", AplTokenKind.Keyword, null),
                new TokenText("name", AplTokenKind.Keyword, null),
                new TokenText("aoe", AplTokenKind.List, null),
            ],
            Tokens(text, check));
    }

    [Fact]
    public void A_Name_The_Hero_Or_The_Text_Does_Not_Have_Is_A_Problem_On_Its_Line()
    {
        const string text = "actions+=/no_such_ability\nactions+=/call_action_list,name=st,if=prev_gcd.nothing";
        var tokens = Tokens(text, Rime.CheckList(text));

        Assert.Contains(new TokenText("no_such_ability", AplTokenKind.Unknown, "Line 1: Rime has no ability named `no_such_ability`."), tokens);
        Assert.Contains(new TokenText("st", AplTokenKind.Unknown, "Line 2: No action list named `st`."), tokens);
        Assert.Contains(new TokenText("prev_gcd.nothing", AplTokenKind.Unknown, "Line 2: Rime has no ability named `nothing`."), tokens);
    }

    [Fact]
    public void A_Line_Written_Twice_Has_Its_Own_Place_And_Line_Number_Each_Time()
    {
        const string line = "actions+=/frost_bolt,if=buff.nothing.up";
        var text = $"{line}\n# between\n{line}";
        var unknown = Rime.CheckList(text).Tokens.Where(t => t.Kind == AplTokenKind.Unknown).ToList();

        Assert.Equal([line.IndexOf("buff."), line.Length + "\n# between\n".Length + line.IndexOf("buff.")], unknown.Select(t => t.Start));
        Assert.Equal(["Line 1: Rime has no aura named `nothing`.", "Line 3: Rime has no aura named `nothing`."], unknown.Select(t => t.Problem));
    }

    [Fact]
    public void The_First_Line_Outside_The_Grammar_Is_The_Error()
    {
        const string text = "actions+=/frost_bolt\n  actions+=/ice_comet,if=worb>=\nactions+=/frost_bolt,if=(";
        var check = Rime.CheckList(text);

        Assert.StartsWith("Line 2: ", check.Error);
        Assert.Equal(text.IndexOf('\n') + 1 + "  actions+=/ice_comet,if=worb>=".Length, check.ErrorStart);
    }

    [Theory]
    [InlineData("buff.nothing.up", "buff.nothing.up", "Rime has no aura named `nothing`.")]
    [InlineData("debuff.nothing.remains", "debuff.nothing.remains", "Rime has no aura named `nothing`.")]
    [InlineData("dot.nothing.ticking", "dot.nothing.ticking", "Rime has no aura named `nothing`.")]
    [InlineData("active_dot.nothing>1", "active_dot.nothing", "Rime has no debuff named `nothing`.")]
    [InlineData("cooldown.nothing.ready", "cooldown.nothing.ready", "Rime has no ability named `nothing`.")]
    [InlineData("action.nothing.execute_time<1", "action.nothing.execute_time", "Rime has no ability named `nothing`.")]
    [InlineData("channel.nothing.ticks>1", "channel.nothing.ticks", "Rime has no ability named `nothing`.")]
    [InlineData("prev.nothing", "prev.nothing", "Rime has no ability named `nothing`.")]
    [InlineData("prev_gcd.nothing", "prev_gcd.nothing", "Rime has no ability named `nothing`.")]
    [InlineData("member.buff.nothing.up", "member.buff.nothing.up", "Rime has no aura named `nothing`.")]
    [InlineData("min:dot.nothing.remains<2", "dot.nothing.remains", "Rime has no aura named `nothing`.")]
    [InlineData("max:debuff.nothing.remains>2", "debuff.nothing.remains", "Rime has no aura named `nothing`.")]
    public void A_Name_With_No_Handle_In_Its_Scope_Is_A_Problem_On_Its_Line(string condition, string token, string problem)
    {
        var text = $"actions+=/frost_bolt\nactions+=/ice_comet,if={condition}";
        var check = Rime.CheckList(text);

        Assert.Null(check.Error);
        var unknown = Assert.Single(check.Tokens, t => t.Kind == AplTokenKind.Unknown);
        Assert.Equal(token, text.Substring(unknown.Start, unknown.Length));
        Assert.Equal($"Line 2: {problem}", unknown.Problem);
    }

    public static TheoryData<string> Heroes => new(Catalog.Heroes.Keys);

    [Theory]
    [MemberData(nameof(Heroes))]
    public void Each_Default_Action_List_Checks_Clean(string hero)
    {
        var vocabulary = AplVocabulary.For(hero);
        foreach (var name in DefaultActionLists.Names(hero))
        {
            var check = vocabulary.CheckList(DefaultActionLists.Read(hero, name)!);

            Assert.Null(check.Error);
            Assert.Empty(check.Tokens.Where(t => t.Problem != null).Select(t => $"{name}: {t.Problem}"));
        }
    }
}
