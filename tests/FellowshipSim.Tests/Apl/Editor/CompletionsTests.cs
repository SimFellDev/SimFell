using FellowshipSim.Core.APL;
using FellowshipSim.Core.APL.Expressions;
using FellowshipSim.Core.APL.Editing;
using FellowshipSim.UI.Apl;

namespace FellowshipSim.Tests.Apl.Editor;

public class CompletionsTests
{
    private readonly AplVocabulary _vocabulary = EditorVocabulary.Create();

    private readonly record struct Accepted(string Text, int Caret);

    private static Accepted Accept(string text, int at, Completion item)
    {
        var (from, to) = CodeEdits.PartAt(text, at);
        return new Accepted(text[..from] + item.Written + text[to..], from + item.Written.Length);
    }

    [Fact]
    public void Empty_word_lists_every_kind_of_value_functions_and_operators_in_that_order()
    {
        var resourceScope = PropertyExpression.ResourcePrefix.TrimEnd('.');
        var expected = PropertyExpression.Scopes.Keys
            .Concat(_vocabulary.Resources.Select(r => r.Slug).Take(1))
            .Append(resourceScope)
            .Concat(_vocabulary.Resources.Select(r => r.Slug).Skip(1))
            .Concat(PropertyExpression.Named.Keys.Select(n => n.Split('.')[0]))
            .Concat(PropertyExpression.Numbered.Select(n => n.ExamplePath.Split('.')[0]))
            .Append(PropertyExpression.MemberScope)
            .Concat(PropertyExpression.ActionValues.Keys)
            .Concat(_vocabulary.BuildNames.Where(b => b.Value.Count > 0).Select(b => b.Key))
            .Append(PropertyExpression.ActiveDotScope)
            .Append(PropertyExpression.VariableScope)
            .Append(PropertyExpression.PrevScope)
            .Append(PropertyExpression.PrevGcdScope)
            .Concat(Enum.GetValues<AplFunction>().Select(f => f.Name()))
            .Concat(["and", "or", "not"])
            .Distinct()
            .ToList();

        Assert.Equal(expected, Completions.For(_vocabulary, "", ["orbs"]).Select(c => c.Text).ToList());
        Assert.DoesNotContain(PropertyExpression.VariableScope, Completions.For(_vocabulary, "").Select(c => c.Text));
    }

    [Fact]
    public void Every_value_the_condition_builder_offers_completes()
    {
        string[] variables = ["orbs"];
        foreach (var kind in ConditionBuilder.Kinds(_vocabulary, variables))
        {
            foreach (var name in kind.Names)
            {
                var properties = kind.Properties is { Count: > 0 } kindProperties ? kindProperties : [null];
                foreach (var property in properties)
                {
                    var path = ConditionBuilder.JoinPath(_vocabulary, new PathParts(kind.Id, name.Slug, property));
                    path = path[(path.IndexOf(':') + 1)..];
                    var dot = path.LastIndexOf('.');
                    var found = Completions.For(_vocabulary, path[..(dot + 1)], variables).Select(c => c.Text);
                    Assert.Contains(path[(dot + 1)..], found);
                }
            }
        }
    }

    [Fact]
    public void Build_parts_active_dots_variables_action_values_and_deficits_have_their_parts()
    {
        Assert.Equal(_vocabulary.BuildNames[PropertyExpression.TalentScope].Select(t => t.Slug), Completions.For(_vocabulary, "talent.").Select(c => c.Text));
        Assert.Equal(_vocabulary.Auras.Select(a => a.Slug), Completions.For(_vocabulary, "active_dot.").Select(c => c.Text));
        Assert.All(Completions.For(_vocabulary, "active_dot."), c => Assert.Equal(AplTokenKind.Debuff, c.Node.Kind));
        Assert.Equal(["orbs", "spent"], Completions.For(_vocabulary, "variable.", ["orbs", "spent"]).Select(c => c.Text));
        Assert.Contains("full_recharge_time", Completions.For(_vocabulary, "full_rech").Select(c => c.Text));
        Assert.Equal(["deficit"], Completions.For(_vocabulary, "winter_orbs.").Select(c => c.Text));
        Assert.Equal(["deficit"], Completions.For(_vocabulary, "resource.winter_orbs.").Select(c => c.Text));
        Assert.All(Completions.For(_vocabulary, "action.ice_comet."), c => Assert.Equal(AplTokenKind.Cooldown, c.Node.Kind));
    }

    [Fact]
    public void Starting_parts_come_before_containing_parts()
    {
        var found = Completions.For(_vocabulary, "w").Select(c => c.Text).ToList();

        var starting = found.TakeWhile(text => text.StartsWith('w')).Count();
        Assert.Equal(["weapon", "winter_orbs", "worb"], found.Take(starting).Order(StringComparer.Ordinal));
        Assert.All(found.Skip(starting), text => Assert.False(text.StartsWith('w')));
        Assert.All(found, text => Assert.Contains("w", text));
    }

    [Fact]
    public void Parts_after_a_dot_are_the_children_and_the_word_is_lower_cased()
    {
        var names = Completions.For(_vocabulary, "BUFF.").ToList();

        Assert.Equal(_vocabulary.Auras.Select(a => a.Slug), names.Select(c => c.Text));
        Assert.All(names, c => Assert.Equal(AplTokenKind.Buff, c.Node.Kind));
        Assert.Equal("Glacial Assault", names.Single(c => c.Text == "glacial_assault").Node.Detail);
        Assert.Equal(PropertyExpression.Scopes[PropertyExpression.CooldownScope],
            Completions.For(_vocabulary, "cooldown.ice_comet.").Select(c => c.Text));
        Assert.Empty(Completions.For(_vocabulary, "nothing."));
    }

    [Fact]
    public void A_debuffs_application_and_a_previous_action_have_their_parts()
    {
        Assert.Contains("oldest", Completions.For(_vocabulary, "debuff.chill.").Select(c => c.Text));
        Assert.Equal(["remains", "refreshable"], Completions.For(_vocabulary, "dot.chill.newest.").Select(c => c.Text));
        Assert.DoesNotContain("oldest", Completions.For(_vocabulary, "buff.chill.").Select(c => c.Text));
        Assert.Equal(_vocabulary.Abilities.Select(a => a.Slug), Completions.For(_vocabulary, "prev.").Select(c => c.Text));
        Assert.Equal(_vocabulary.Abilities.Select(a => a.Slug), Completions.For(_vocabulary, "prev_gcd.").Select(c => c.Text));
        Assert.Equal(AplTokenKind.Function, Completions.For(_vocabulary, "floo").Single().Node.Kind);
    }

    [Fact]
    public void A_finished_name_completes_nothing_and_a_name_with_parts_after_it_has_more()
    {
        Assert.Empty(Completions.For(_vocabulary, "and"));
        Assert.Empty(Completions.For(_vocabulary, "buff.chill.up"));

        Assert.Equal(["buff", "debuff"], Completions.For(_vocabulary, "buff").Select(c => c.Text));
        Assert.True(Completions.For(_vocabulary, "buff")[0].HasMore);
        var resource = Completions.For(_vocabulary, "winter").First();
        Assert.Equal("winter_orbs", resource.Text);
        Assert.False(resource.HasMore);
        Assert.Equal("Winter Orbs", resource.Node.Detail);
    }

    [Fact]
    public void A_list_opens_on_a_word_and_covers_the_part_at_the_caret()
    {
        Assert.Null(CodeEdits.Open(_vocabulary, "3", 1, true));
        Assert.Null(CodeEdits.Open(_vocabulary, "x and ", 6, false));
        Assert.Null(CodeEdits.Open(_vocabulary, "zzz", 3, false));

        var always = CodeEdits.Open(_vocabulary, "x and ", 6, true);
        Assert.NotNull(always);
        Assert.Equal(Completions.For(_vocabulary, "").Count, always.Items.Count);

        var list = CodeEdits.Open(_vocabulary, "x and bufxy", 8, false)!;
        Assert.Equal(6, list.From);
        Assert.Equal(11, list.To);
    }

    [Fact]
    public void A_list_reads_the_path_before_the_caret_only()
    {
        var list = CodeEdits.Open(_vocabulary, "buff.ch and x", 7, false)!;

        Assert.Equal("chill", Assert.Single(list.Items).Text);
        Assert.Equal(5, list.From);
        Assert.Equal(7, list.To);
    }

    [Fact]
    public void A_pick_replaces_the_part_at_the_caret_and_a_scope_is_written_with_its_dot()
    {
        var buff = Completions.For(_vocabulary, "bu").First();
        Assert.Equal(new Accepted("x and buff.", 11), Accept("x and bu", 8, buff));
        Assert.Equal(new Accepted("buff. and y", 5), Accept("bufxy and y", 2, buff));

        var chill = Completions.For(_vocabulary, "buff.c").First();
        Assert.Equal(new Accepted("buff.chill.", 11), Accept("buff.c", 6, chill));

        var orbs = Completions.For(_vocabulary, "winter").First();
        Assert.Equal(new Accepted("winter_orbs >= 3", 11), Accept("wi >= 3", 2, orbs));
    }
}
