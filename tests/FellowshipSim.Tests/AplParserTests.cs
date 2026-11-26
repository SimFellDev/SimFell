using FellowshipSim.Core.APL;
using FellowshipSim.Core.APL.Expressions;
using Superpower;

namespace FellowshipSim.Tests;

public class AplParserTests
{
    [Theory]
    [InlineData("a&b|c", "((a & b) | c)")]
    [InlineData("a|b&c", "(a | (b & c))")]
    [InlineData("!a&b", "(!(a) & b)")]
    [InlineData("!(a|b)", "!((a | b))")]
    [InlineData("x<=2&y>-1.5", "((x <= 2) & (y > -(1.5)))")]
    [InlineData("-x<-(y)", "(-(x) < -(y))")]
    [InlineData("!-x", "!(-(x))")]
    [InlineData("--1", "-(-(1))")]
    [InlineData("x==1|x=2|x!=3", "(((x = 1) | (x = 2)) | (x != 3))")]
    [InlineData("buff.glacial_assault.stack>=3", "(buff.glacial_assault.stack >= 3)")]
    public void Expression_Precedence_And_Operators(string text, string expected) =>
        Assert.Equal(expected, AplParser.ParseExpression(text).ToString());

    /// <summary>Each health, party and incoming damage value, and the member scope, parse as one path and format back.</summary>
    [Theory]
    [InlineData("health.pct<50", "health.pct", null, null, null)]
    [InlineData("health.deficit>health.max*0.2", "health.deficit", null, null, null)]
    [InlineData("absorb=0", "absorb", null, null, null)]
    [InlineData("incoming_damage_5s>health*0.3", "incoming_damage_5s", null, null, null)]
    [InlineData("incoming_damage_3s.pct>=20", "incoming_damage_3s.pct", null, null, null)]
    [InlineData("party.below.50>=2", "party.below.50", null, null, null)]
    [InlineData("party.health.pct.min<party.health.pct.avg-20", "party.health.pct.min", null, null, null)]
    [InlineData("tank.health.pct<healer.health.pct", "tank.health.pct", null, null, null)]
    [InlineData("member.health.pct<40", "member.health.pct", "member", null, "health.pct")]
    [InlineData("member.role.tank&!member.is_hero", "member.role.tank", "member", null, "role.tank")]
    [InlineData("member.buff.solar_shield.remains<2", "member.buff.solar_shield.remains", "member.buff", "solar_shield", "remains")]
    public void Health_Party_And_Member_Paths_Parse_And_Format(string text, string first, string? scope, string? name, string? property)
    {
        var expression = AplParser.ParseExpression(text);
        var path = FirstPath(expression);
        Assert.Equal(first, path.PropertyPath);
        Assert.Equal(scope, path.Scope);
        Assert.Equal(name, path.Name);
        Assert.Equal(property, path.Property);
        string formatted = AplFormatter.Format(expression);
        Assert.Equal(expression.ToString(), AplParser.ParseExpression(formatted).ToString());
        Assert.Equal(formatted, AplFormatter.Format(AplParser.ParseExpression(formatted)));
    }

    /// <summary>
    /// Every named value, every numbered value at its example number, every member value and every member aura property,
    /// from the tables.
    /// </summary>
    public static TheoryData<string> EveryNewPath()
    {
        var paths = new TheoryData<string>();
        foreach (string named in PropertyExpression.Named.Keys) paths.Add(named);
        foreach (var numbered in PropertyExpression.Numbered) paths.Add(numbered.ExamplePath);
        foreach (string value in PropertyExpression.MemberValues.Keys) paths.Add($"{PropertyExpression.MemberScope}.{value}");
        foreach (string property in PropertyExpression.MemberAuraProperties) paths.Add($"{PropertyExpression.MemberBuffScope}.solar_shield.{property}");
        return paths;
    }

    [Theory]
    [MemberData(nameof(EveryNewPath))]
    public void Each_Named_Numbered_And_Member_Path_Parses_Formats_And_Round_Trips(string path)
    {
        string text = $"{path}>=1&!{path}";
        var expression = AplParser.ParseExpression(text);
        Assert.Equal($"(({path} >= 1) & !({path}))", expression.ToString());
        string formatted = AplFormatter.Format(expression);
        Assert.Equal(expression.ToString(), AplParser.ParseExpression(formatted).ToString());
        Assert.Equal(path, FirstPath(expression).PropertyPath);
    }

    [Fact]
    public void A_Party_Member_Target_If_Parses_On_An_Action()
    {
        var action = AplParser.ParseActionLine("actions+=/brilliant_flare,target_if=min:member.health.pct,if=member.health.pct<60&party.below.80>=1")!;

        Assert.Equal(AplTargetSelection.Min, action.TargetIf!.Selection);
        Assert.Equal("member.health.pct", action.TargetIf.Expression.ToString());
        Assert.Equal("((member.health.pct < 60) & (party.below.80 >= 1))", action.Condition!.ToString());
    }

    private static PropertyExpression FirstPath(IAplExpression expression) => expression switch
    {
        PropertyExpression p => p,
        BinaryOpExpression b => FirstPath(b.Left),
        UnaryOpExpression u => FirstPath(u.Operand),
        GroupExpression g => FirstPath(g.Inner),
        _ => throw new InvalidOperationException(expression.ToString()),
    };

    [Fact]
    public void Expression_Builds_Typed_Operators()
    {
        var expr = Assert.IsType<BinaryOpExpression>(AplParser.ParseExpression("!a&b<1"));
        Assert.Equal(BinaryOperator.And, expr.Operator);
        Assert.Equal(UnaryOperator.Not, Assert.IsType<UnaryOpExpression>(expr.Left).Operator);
        Assert.Equal(BinaryOperator.Less, Assert.IsType<BinaryOpExpression>(expr.Right).Operator);
        Assert.Equal(1.0, Assert.IsType<ConstantExpression>(((BinaryOpExpression)expr.Right).Right).Value);
    }

    [Theory]
    [InlineData("a+b*c", "(a + (b * c))")]
    [InlineData("a-b-c", "((a - b) - c)")]
    [InlineData("a%b%%c", "((a % b) %% c)")]
    [InlineData("-a*b", "(-(a) * b)")]
    [InlineData("a--b", "(a - -(b))")]
    [InlineData("a+1>b*2&c", "(((a + 1) > (b * 2)) & c)")]
    [InlineData("(a+b)*c", "((a + b) * c)")]
    public void Expression_Arithmetic_Precedence(string text, string expected) =>
        Assert.Equal(expected, AplParser.ParseExpression(text).ToString());

    [Theory]
    [InlineData("1+2*3", 7.0)]
    [InlineData("10-4-3", 3.0)]
    [InlineData("7%2", 3.5)]
    [InlineData("7%%3", 1.0)]
    [InlineData("-2*3", -6.0)]
    [InlineData("5%0", 0.0)]
    [InlineData("5%%0", 0.0)]
    [InlineData("2+2=4", 1.0)]
    public void Expression_Arithmetic_Evaluates(string text, double expected) =>
        // Constant-only expressions never read the hero or the simulation.
        Assert.Equal(expected, AplParser.ParseExpression(text).EvaluateNumeric(null!, null!));

    [Theory]
    [InlineData("1-1", false)]
    [InlineData("3%%3", false)]
    [InlineData("1+1", true)]
    public void Expression_Arithmetic_As_Condition(string text, bool expected) =>
        Assert.Equal(expected, AplParser.ParseExpression(text).Evaluate(null!, null!));

    [Fact]
    public void Expression_Builds_Minus()
    {
        var expr = Assert.IsType<UnaryOpExpression>(AplParser.ParseExpression("-2.5"));
        Assert.Equal(UnaryOperator.Minus, expr.Operator);
        Assert.Equal(2.5, Assert.IsType<ConstantExpression>(expr.Operand).Value);
    }

    [Theory]
    [InlineData("x-")]
    [InlineData("a*")]
    [InlineData("a+*b")]
    [InlineData("a/b")]
    [InlineData("a&b c")]
    [InlineData("(a&b")]
    [InlineData("a)")]
    [InlineData("a&")]
    [InlineData("")]
    [InlineData("a@b")]
    public void Expression_Malformed_Throws(string text) =>
        Assert.Throws<ParseException>(() => AplParser.ParseExpression(text));

    [Theory]
    [InlineData("actions+=/frost_bolt", "frost_bolt")]
    [InlineData("actions=frost_bolt", "frost_bolt")]
    [InlineData("actions.aoe+=/frost_bolt", "frost_bolt")]
    [InlineData("frost_bolt,if=buff.x.down", "frost_bolt,if=buff.x.down")]
    [InlineData("actions+=/cold_snap,if=x=1", "cold_snap,if=(x = 1)")]
    [InlineData("actions+=/cold_snap,line_cd=5,if=a", "cold_snap,if=a")]
    [InlineData("actions+=/run_action_list,name=aoe,if=a", "run_action_list,name=aoe,if=a")]
    public void ActionLine_Forms(string line, string expected) =>
        Assert.Equal(expected, AplParser.ParseActionLine(line)!.ToString());

    [Theory]
    [InlineData("snapshot_stats")]
    [InlineData("actions.precombat+=/snapshot_stats")]
    public void ActionLine_Snapshot_Stats_Is_Skipped(string line) =>
        Assert.Null(AplParser.ParseActionLine(line));

    [Fact]
    public void Script_Skips_Comments_And_Blank_Lines()
    {
        var actions = AplParser.ParseScript("""
            # opener
            actions=ice_comet

            actions+=/frost_bolt
            """);
        Assert.Equal(["ice_comet", "frost_bolt"], actions.Actions.Select(a => a.AbilityName));
    }

    [Fact]
    public void Script_Error_Names_The_Line()
    {
        var e = Assert.Throws<ParseException>(() => AplParser.ParseScript("actions=a\n# c\nactions+=/b,if=(x"));
        Assert.StartsWith("APL line 3:", e.Message);
    }
}
