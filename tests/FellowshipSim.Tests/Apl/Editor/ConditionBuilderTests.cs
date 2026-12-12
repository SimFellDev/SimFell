using FellowshipSim.Core;
using FellowshipSim.Core.APL;
using FellowshipSim.Core.APL.Editing;
using FellowshipSim.Core.APL.Expressions;
using FellowshipSim.UI.Apl;

namespace FellowshipSim.Tests.Apl.Editor;

public class ConditionBuilderTests
{
    private readonly AplVocabulary _vocabulary = EditorVocabulary.Create();

    [Theory]
    [InlineData("worb >= 3")]
    [InlineData("worb >= 3 and not buff.chill.up")]
    [InlineData("not (worb < 2) or buff.chill.up and cooldown.ice_comet.ready")]
    [InlineData("active_enemies > 2 and (buff.chill.stack = 3 or not (worb != 0.5))")]
    [InlineData("worb > -1")]
    [InlineData("(active_enemies - active_dot.chill) >= 1 and worb % 2 >= dungeon_event.adds.count")]
    [InlineData("cooldown.ice_comet.full_recharge_time <= (gcd.max * 3 + worb * 0.4) or not (worb - 1)")]
    [InlineData("worb < spirit and 3")]
    [InlineData("a < b <= c and dot.x.remains - 100 * (target.time_to_die >= 15) - 100 * (target.time_to_die >= 24)")]
    [InlineData("-not worb + not -spirit * --3 and not not a")]
    [InlineData("(a or b) * 2 = 0 and (a and (b or c)) > 1")]
    [InlineData("floor(dot.x.oldest.remains) < 3 and max(worb, spirit * 2, 1) >= 2 or not prev.frost_bolt")]
    [InlineData("-abs(worb - 1) + min(a and b, (c or d)) * ceil(not x)")]
    [InlineData("min:dot.engulfing_flames.remains < gcd and max:debuff.x.remains >= 2")]
    public void Rows_write_the_text_they_were_read_from(string text)
    {
        var rows = ConditionRow.From(AplCondition.Rows(AplParser.ParseExpression(text)));

        Assert.Equal(text, ConditionBuilder.Text(rows));
    }

    [Fact]
    public void Every_built_in_expression_has_rows_that_write_its_text()
    {
        var expressions = BuiltInActions().SelectMany(a => new[] { a.Action.Condition, a.Action.TargetExpression }).OfType<string>().ToList();

        Assert.NotEmpty(expressions);
        Assert.All(expressions, text => Assert.Equal(text, ConditionBuilder.Text(ConditionRow.From(AplCondition.Rows(AplParser.ParseExpression(text))))));
    }

    [Fact]
    public void Every_expression_of_the_grammar_has_rows_that_write_its_text()
    {
        var random = new Random(1);
        for (var i = 0; i < 2000; i++)
        {
            var text = AplFormatter.Format(Expression(random, 4), AplOperatorStyle.Words);
            var parsed = AplParser.ParseExpression(text);
            var expected = AplFormatter.Format(parsed, AplOperatorStyle.Words);

            Assert.Equal(expected, ConditionBuilder.Text(ConditionRow.From(AplCondition.Rows(parsed))));
        }
    }

    private static readonly string[] GeneratedPaths = ["worb", "buff.chill.up", "cooldown.ice_comet.remains", "talent.icy_talons"];

    private static IAplExpression Expression(Random random, int depth)
    {
        var pick = depth == 0 ? random.Next(2) : random.Next(7);
        return pick switch
        {
            0 => new PropertyExpression(GeneratedPaths[random.Next(GeneratedPaths.Length)]),
            1 => new ConstantExpression(new[] { 0, 1, 2.5, 100 }[random.Next(4)]),
            2 => new UnaryOpExpression(random.Next(2) == 0 ? UnaryOperator.Not : UnaryOperator.Minus, Expression(random, depth - 1)),
            3 => new GroupExpression(Expression(random, depth - 1)),
            4 => random.Next(2) == 0
                ? new FunctionExpression(AplFunction.Floor, [Expression(random, depth - 1)])
                : new FunctionExpression(AplFunction.Max, [Expression(random, depth - 1), Expression(random, depth - 1)]),
            _ => new BinaryOpExpression(Expression(random, depth - 1), Enum.GetValues<BinaryOperator>()[random.Next(Enum.GetValues<BinaryOperator>().Length)],
                Expression(random, depth - 1)),
        };
    }

    [Fact]
    public void Every_name_in_a_built_in_expression_is_in_its_kind()
    {
        var missing = new List<string>();
        foreach (var hero in BuiltInActions().GroupBy(a => a.Hero))
        {
            var vocabulary = AplVocabulary.For(hero.Key);
            foreach (var list in hero.GroupBy(a => a.List))
            {
                var kinds = ConditionBuilder.Kinds(vocabulary, ConditionBuilder.Variables([new ActionList(list.Key, list.Select(a => EditorAction.From(a.Action)).ToList())]));
                foreach (var path in list.SelectMany(a => new[] { a.Action.Condition, a.Action.TargetExpression }).OfType<string>()
                             .SelectMany(text => Paths(AplCondition.Rows(AplParser.ParseExpression(text)))).Distinct())
                {
                    var parts = ConditionBuilder.SplitPath(vocabulary, path);
                    var kind = kinds.Single(k => k.Id == parts.Kind);
                    if (!ConditionBuilder.Knows(kind, parts.Name) || (kind.Properties != null && !kind.Properties.Contains(parts.Property!)))
                    {
                        missing.Add($"{hero.Key} {list.Key}: {path} ({parts.Kind})");
                    }
                }
            }
        }

        Assert.True(missing.Count == 0, string.Join(Environment.NewLine, missing));
    }

    [Fact]
    public void Every_path_the_text_completes_is_a_value_of_the_builder()
    {
        string[] variables = ["orbs"];
        var kinds = ConditionBuilder.Kinds(_vocabulary, variables);
        var paths = new List<string>();
        void Walk(CompletionNode node, string prefix)
        {
            foreach (var (text, child) in node.Children)
            {
                var path = prefix.Length > 0 ? $"{prefix}.{text}" : text;
                if (child.Leaf && child.Kind is not (AplTokenKind.Function or AplTokenKind.Operator)) paths.Add(path);
                Walk(child, path);
            }
        }
        Walk(Completions.TreeOf(_vocabulary), "");
        foreach (var aura in _vocabulary.Auras)
        {
            foreach (var aggregate in Enum.GetValues<AplEnemyAggregate>())
            {
                paths.Add($"{aggregate.Prefix()}:{PropertyExpression.DotScope}.{aura.Slug}.{AplEnemyAggregates.Property}");
                paths.Add($"{aggregate.Prefix()}:{PropertyExpression.DebuffScope}.{aura.Slug}.{AplEnemyAggregates.Property}");
            }
        }
        paths.AddRange(variables.Select(v => $"{PropertyExpression.VariableScope}.{v}"));
        Assert.Contains("buff.chill.up", paths);
        Assert.Contains("winter_orbs.deficit", paths);
        Assert.Contains("prev_gcd.frost_bolt", paths);

        var missing = paths.Where(path =>
        {
            var parts = ConditionBuilder.SplitPath(_vocabulary, path);
            var kind = kinds.SingleOrDefault(k => k.Id == parts.Kind);
            return kind == null || !ConditionBuilder.Knows(kind, parts.Name) || (kind.Properties != null && !kind.Properties.Contains(parts.Property!));
        }).ToList();
        Assert.True(missing.Count == 0, string.Join(Environment.NewLine, missing));
    }

    private static IEnumerable<string> Paths(IEnumerable<AplConditionItem> rows) => rows.SelectMany(row =>
        row.Items is { } items ? Paths(items)
        : (row.Left ?? []).Concat((row.Comparisons ?? []).SelectMany(c => c.Terms)).SelectMany(Paths));

    private static IEnumerable<string> Paths(AplTerm term) =>
        term.Items is { } items ? Paths(items) : term.Path is { } path ? [path] : [];

    private readonly record struct BuiltInAction(string Hero, string List, AplDocumentAction Action);

    private readonly record struct PathCase(string Path, PathParts Expected);

    private static IEnumerable<BuiltInAction> BuiltInActions() =>
        Catalog.Heroes.Keys.SelectMany(hero => DefaultActionLists.Names(hero)
            .SelectMany(name => AplDocument.Parse(DefaultActionLists.Read(hero, name)!).Select(action => new BuiltInAction(hero, name, action))));

    [Fact]
    public void A_term_without_a_value_and_a_row_or_group_without_such_terms_are_left_out()
    {
        List<ConditionRow> rows =
        [
            new() { Left = [new ConditionTerm()] },
            new()
            {
                Join = "or", Left = [new ConditionTerm { Path = "worb" }, new ConditionTerm { Operator = "+" }],
                Comparisons = [new ConditionComparison { Comparison = ">=" }],
            },
            new() { Join = "and", Items = [new ConditionRow { Left = [new ConditionTerm()] }] },
            new() { Join = null, Not = true, Items = [new ConditionRow { Left = [new ConditionTerm { Path = "a" }] }, new ConditionRow { Join = "or", Left = [new ConditionTerm { Path = "b" }] }] },
            new()
            {
                Left =
                [
                    new ConditionTerm(),
                    new ConditionTerm { Operator = "*", Number = 2, Prefix = "-" },
                    new ConditionTerm { Operator = "-", Items = [new ConditionRow { Left = [new ConditionTerm { Path = "c", Prefix = "!" }] }] },
                ],
            },
        ];

        Assert.Equal("worb >= 0 and not (a or b) and -2 - (not c)", ConditionBuilder.Text(rows));
    }

    [Fact]
    public void Paths_split_into_kind_name_and_property()
    {
        Assert.Equal(new PathParts("buff", "chill", "up"), ConditionBuilder.SplitPath(_vocabulary, "buff.chill.up"));
        Assert.Equal(new PathParts(ConditionBuilder.ResourceKind, "worb", ConditionBuilder.CurrentProperty), ConditionBuilder.SplitPath(_vocabulary, PropertyExpression.ResourcePrefix + "worb"));
        Assert.Equal(new PathParts(ConditionBuilder.ResourceKind, "winter_orbs", ConditionBuilder.DeficitProperty), ConditionBuilder.SplitPath(_vocabulary, "winter_orbs.deficit"));
        Assert.Equal(new PathParts(ConditionBuilder.NamedKind, "target.health.pct"), ConditionBuilder.SplitPath(_vocabulary, "target.health.pct"));
        Assert.Equal(new PathParts(ConditionBuilder.ActionValueKind, "full_recharge_time"), ConditionBuilder.SplitPath(_vocabulary, "full_recharge_time"));
        Assert.Equal(new PathParts(PropertyExpression.TalentScope, "icy_talons"), ConditionBuilder.SplitPath(_vocabulary, "talent.icy_talons"));
        Assert.Equal(new PathParts(PropertyExpression.ActiveDotScope, "chill"), ConditionBuilder.SplitPath(_vocabulary, "active_dot.chill"));
        Assert.Equal(new PathParts(PropertyExpression.VariableScope, "x"), ConditionBuilder.SplitPath(_vocabulary, "variable.x"));
        Assert.Equal(new PathParts("dot", "chill", "min:remains"), ConditionBuilder.SplitPath(_vocabulary, "min:dot.chill.remains"));
        Assert.Equal(new PathParts("debuff", "chill", "max:remains"), ConditionBuilder.SplitPath(_vocabulary, "max:debuff.chill.remains"));
        Assert.Equal(new PathParts(ConditionBuilder.NamedKind, "min:buff.chill.remains"), ConditionBuilder.SplitPath(_vocabulary, "min:buff.chill.remains"));
        Assert.Equal("min:dot.chill.remains", ConditionBuilder.JoinPath(_vocabulary, new PathParts("dot", "chill", "min:remains")));
        Assert.Equal("max:debuff.chill.remains", ConditionBuilder.JoinPath(_vocabulary, new PathParts("debuff", "chill", "max:remains")));
        Assert.Equal(new PathParts(ConditionBuilder.NamedKind, "member.incoming_damage_5s"), ConditionBuilder.SplitPath(_vocabulary, "member.incoming_damage_5s"));

        Assert.Equal("cooldown.ice_comet.ready", ConditionBuilder.JoinPath(_vocabulary, new PathParts("cooldown", "ice_comet", "ready")));
        Assert.Equal("worb", ConditionBuilder.JoinPath(_vocabulary, new PathParts(ConditionBuilder.ResourceKind, "worb", ConditionBuilder.CurrentProperty)));
        Assert.Equal("worb.deficit", ConditionBuilder.JoinPath(_vocabulary, new PathParts(ConditionBuilder.ResourceKind, "worb", ConditionBuilder.DeficitProperty)));
        Assert.Equal("weapon.chronoshift", ConditionBuilder.JoinPath(_vocabulary, new PathParts(PropertyExpression.WeaponScope, "chronoshift")));
        Assert.Equal("charges", ConditionBuilder.JoinPath(_vocabulary, new PathParts(ConditionBuilder.ActionValueKind, "charges")));
    }

    [Fact]
    public void Numbered_and_member_paths_are_values_of_the_builder()
    {
        var kinds = ConditionBuilder.Kinds(_vocabulary, []);
        foreach (var (path, expected) in new PathCase[]
                 {
                     new("party.below.50", new PathParts(ConditionBuilder.NamedKind, "party.below.50")),
                     new("party.below.35", new PathParts(ConditionBuilder.NamedKind, "party.below.35")),
                     new("incoming_damage_3s.pct", new PathParts(ConditionBuilder.NamedKind, "incoming_damage_3s.pct")),
                     new("incoming_damage_12s", new PathParts(ConditionBuilder.NamedKind, "incoming_damage_12s")),
                     new("member.health.pct", new PathParts(ConditionBuilder.MemberKind, "health.pct")),
                     new("member.is_hero", new PathParts(ConditionBuilder.MemberKind, "is_hero")),
                     new("member.buff.chill.remains", new PathParts(ConditionBuilder.MemberBuffKind, "chill", "remains")),
                 })
        {
            var parts = ConditionBuilder.SplitPath(_vocabulary, path);
            Assert.Equal(expected, parts);
            Assert.Equal(path, ConditionBuilder.JoinPath(_vocabulary, parts));
            var kind = kinds.Single(k => k.Id == parts.Kind);
            Assert.True(ConditionBuilder.Knows(kind, parts.Name), path);
            Assert.NotNull(ConditionBuilder.Listed(kind, parts.Name));
        }
        var named = kinds.Single(k => k.Id == ConditionBuilder.NamedKind);
        Assert.Equal("Party members under 35% health", ConditionBuilder.Listed(named, "party.below.35")!.Name);
        Assert.False(ConditionBuilder.Knows(named, "party.below.x"));
        Assert.False(ConditionBuilder.Knows(kinds.Single(k => k.Id == ConditionBuilder.MemberKind), "health"));
    }

    [Fact]
    public void Kinds_are_the_scopes_resource_fight_value_action_build_enemies_and_variables()
    {
        var kinds = ConditionBuilder.Kinds(_vocabulary, ["will_spend_orbs"]);

        Assert.Equal(
            [
                .. PropertyExpression.Scopes.Keys, ConditionBuilder.ResourceKind, ConditionBuilder.NamedKind, ConditionBuilder.MemberKind,
                ConditionBuilder.MemberBuffKind, ConditionBuilder.ActionValueKind,
                .. PropertyExpression.BuildScopes.Keys, PropertyExpression.ActiveDotScope, PropertyExpression.VariableScope,
                PropertyExpression.PrevScope, PropertyExpression.PrevGcdScope,
            ],
            kinds.Select(k => k.Id));
        Assert.Equal("Debuff on target", kinds.Single(k => k.Id == PropertyExpression.DebuffScope).Label);
        Assert.Equal(_vocabulary.Abilities, kinds.Single(k => k.Id == PropertyExpression.CooldownScope).Names);
        Assert.Equal(["will_spend_orbs"], kinds.Single(k => k.Id == PropertyExpression.VariableScope).Names.Select(n => n.Slug));
        Assert.Equal(PropertyExpression.ActionValues.Keys, kinds.Single(k => k.Id == ConditionBuilder.ActionValueKind).Names.Select(n => n.Slug));
    }

    [Fact]
    public void Variables_are_the_names_the_variable_actions_set()
    {
        var actions = AplDocument.Parse("actions=variable,name=a,value=1\nactions+=/frost_bolt\nactions+=/variable,name=b,op=reset\nactions+=/variable,name=a,value=2");

        Assert.Equal(["a", "b"], ConditionBuilder.Variables([new ActionList("default", actions.Select(EditorAction.From).ToList())]));
    }

    [Fact]
    public void Every_kind_has_its_own_colour()
    {
        var css = File.ReadAllText(Path.Combine(TestPaths.RepositoryRoot, "src", "FellowshipSim.UI", "wwwroot", "css", "app.css"));
        var colours = ConditionBuilder.Kinds(_vocabulary, []).ToDictionary(k => k.Id, k =>
        {
            var match = System.Text.RegularExpressions.Regex.Match(css, $@"--kind-{k.Id}:\s*([^;]+);");
            Assert.True(match.Success, $"app.css has no --kind-{k.Id}.");
            return match.Groups[1].Value.Trim();
        });

        Assert.Equal(colours.Count, colours.Values.Distinct().Count());
    }

    [Fact]
    public void A_shared_name_shows_its_slug()
    {
        var resource = ConditionBuilder.Kinds(_vocabulary, []).Single(k => k.Id == ConditionBuilder.ResourceKind);

        Assert.Equal("Winter Orbs (worb)", ConditionBuilder.NameLabel(resource, resource.Names.Single(n => n.Slug == "worb")));
        var buff = ConditionBuilder.Kinds(_vocabulary, []).First();
        Assert.Equal("Chill", ConditionBuilder.NameLabel(buff, buff.Names.First()));
    }

    [Theory]
    [InlineData("(worb >= 3 or buff.chill.up) and not (a and (b or c))")]
    [InlineData("(active_enemies - active_dot.chill) >= 1")]
    [InlineData("(a or b and (c or d)) * 2 = 0")]
    public void Groups_write_their_text_open_or_closed(string text)
    {
        var rows = ConditionRow.From(AplCondition.Rows(AplParser.ParseExpression(text)));
        Assert.Equal(text, ConditionBuilder.Text(rows));

        foreach (var group in ConditionBuilder.Groups(rows)) group.Collapsed = true;
        var copy = rows.Select(r => r.Clone()).ToList();

        Assert.Equal(text, ConditionBuilder.Text(rows));
        Assert.Equal(text, ConditionBuilder.Text(copy));
        Assert.All(ConditionBuilder.Groups(copy), group => Assert.True(group.Collapsed));
    }

    [Fact]
    public void Groups_are_every_group_at_every_depth()
    {
        var rows = ConditionRow.From(AplCondition.Rows(AplParser.ParseExpression("(a or (b and c)) and d * (e or f and (g or h)) > 1")));

        Assert.Equal(["a or (b and c)", "b and c", "g or h"], ConditionBuilder.Groups(rows).Select(g => ConditionBuilder.Text(g.Items!)));
    }

    [Fact]
    public void Each_kind_has_the_token_kind_of_its_names()
    {
        var tokens = new HashSet<AplTokenKind>();
        foreach (var hero in Catalog.Heroes.Keys)
        {
            var vocabulary = AplVocabulary.For(hero);
            foreach (var kind in ConditionBuilder.Kinds(vocabulary, ["x"]).Where(k => k.Names.Count > 0))
            {
                var path = ConditionBuilder.JoinPath(vocabulary, new PathParts(kind.Id, kind.Names[0].Slug, kind.Properties?.FirstOrDefault()));

                Assert.True(vocabulary.Classify(new PropertyExpression(path)).Kind == kind.Token, $"{hero} {kind.Label}: {path}");
                tokens.Add(kind.Token);
            }
        }

        Assert.Equal([AplTokenKind.Named, AplTokenKind.Resource, AplTokenKind.Buff, AplTokenKind.Debuff, AplTokenKind.Cooldown], tokens.Order());
    }

    [Fact]
    public void A_picked_name_takes_its_kinds_first_property_or_keeps_the_property_it_has()
    {
        var kinds = ConditionBuilder.Kinds(_vocabulary, []);
        var aura = kinds.Single(k => k.Id == PropertyExpression.BuffScope).Properties!;
        var term = new ConditionTerm { Number = 4 };

        ConditionBuilder.Apply(term, new ValuePick(PropertyExpression.BuffScope, "chill"), _vocabulary, kinds);
        Assert.Equal($"buff.chill.{aura[0]}", term.Path);
        Assert.Null(term.Number);

        term.Path = $"buff.chill.{aura[1]}";
        ConditionBuilder.Apply(term, new ValuePick(PropertyExpression.BuffScope, "glacial_assault"), _vocabulary, kinds);
        Assert.Equal($"buff.glacial_assault.{aura[1]}", term.Path);

        ConditionBuilder.Apply(term, new ValuePick(ConditionBuilder.ResourceKind, "worb"), _vocabulary, kinds);
        Assert.Equal("worb", term.Path);

        ConditionBuilder.Apply(term, new ValuePick(PropertyExpression.TalentScope, "icy_talons"), _vocabulary, kinds);
        Assert.Equal("talent.icy_talons", term.Path);
    }

    [Fact]
    public void A_debuffs_min_and_max_are_properties_of_its_kind_with_a_doc()
    {
        var kinds = ConditionBuilder.Kinds(_vocabulary, []);
        foreach (var scope in new[] { PropertyExpression.DebuffScope, PropertyExpression.DotScope })
        {
            var properties = kinds.Single(k => k.Id == scope).Properties!;
            Assert.Contains("min:remains", properties);
            Assert.Contains("max:remains", properties);
            Assert.Equal("Shortest time remaining on any enemy", ConditionBuilder.PropertyDoc(scope, "min:remains")!.Label);
        }
        Assert.DoesNotContain("min:remains", kinds.Single(k => k.Id == PropertyExpression.BuffScope).Properties!);

        var term = new ConditionTerm { Path = "min:dot.chill.remains" };
        ConditionBuilder.Apply(term, new ValuePick(PropertyExpression.DotScope, "glacial_assault"), _vocabulary, kinds);
        Assert.Equal("min:dot.glacial_assault.remains", term.Path);
        ConditionBuilder.Apply(term, new ValuePick(PropertyExpression.BuffScope, "chill"), _vocabulary, kinds);
        Assert.Equal("buff.chill.up", term.Path);
    }

    [Fact]
    public void A_picked_number_group_or_prefix_changes_the_term()
    {
        var kinds = ConditionBuilder.Kinds(_vocabulary, []);
        var term = new ConditionTerm { Operator = "*", Prefix = "-", Path = "worb" };

        ConditionBuilder.Apply(term, new ValuePick(ConditionBuilder.PrefixKind, Prefix: "!"), _vocabulary, kinds);
        Assert.Equal("!-", term.Prefix);

        ConditionBuilder.Apply(term, new ValuePick(ConditionBuilder.GroupKind), _vocabulary, kinds);
        Assert.Equal("*", term.Operator);
        Assert.Equal("!-", term.Prefix);
        Assert.Null(term.Path);
        Assert.Null(term.Number);
        var held = Assert.Single(Assert.Single(term.Items!).Left!);
        Assert.Null(held.Operator);
        Assert.Null(held.Prefix);
        Assert.Equal("worb", held.Path);
        Assert.Equal("a * not -(worb)", ConditionBuilder.Text([new ConditionTerm { Path = "a" }, term]));

        ConditionBuilder.Apply(term, new ValuePick(ConditionBuilder.NumberKind), _vocabulary, kinds);
        Assert.Equal("*", term.Operator);
        Assert.Equal("!-", term.Prefix);
        Assert.Null(term.Path);
        Assert.Equal(0d, term.Number);
        Assert.Null(term.Items);
    }

    [Fact]
    public void A_picked_function_takes_the_term_as_its_first_argument()
    {
        var kinds = ConditionBuilder.Kinds(_vocabulary, []);
        var term = new ConditionTerm { Operator = "*", Prefix = "-", Path = "worb" };
        var side = new[] { new ConditionTerm { Path = "a" }, term };

        ConditionBuilder.Apply(term, new ValuePick(ConditionBuilder.FunctionKind, "floor"), _vocabulary, kinds);
        Assert.Equal("*", term.Operator);
        Assert.Equal("-", term.Prefix);
        Assert.Equal("floor", term.Function);
        Assert.Null(term.Path);
        Assert.Equal("a * -floor(worb)", ConditionBuilder.Text(side));

        ConditionBuilder.Apply(term, new ValuePick(ConditionBuilder.FunctionKind, "max"), _vocabulary, kinds);
        Assert.Equal("a * -max(worb, 0)", ConditionBuilder.Text(side));
        ConditionBuilder.Apply(term, new ValuePick(ConditionBuilder.FunctionKind, "abs"), _vocabulary, kinds);
        Assert.Equal("a * -abs(worb)", ConditionBuilder.Text(side));

        ConditionBuilder.Apply(term, new ValuePick(ConditionBuilder.NumberKind), _vocabulary, kinds);
        Assert.Null(term.Function);
        Assert.Null(term.Arguments);
        Assert.Equal(0d, term.Number);

        var row = ConditionBuilder.RowFor(new ValuePick(ConditionBuilder.FunctionKind, "min"), "and", false, _vocabulary, kinds);
        Assert.Equal("min(0, 0)", ConditionBuilder.Text([row]));
    }

    [Fact]
    public void A_function_with_an_empty_argument_is_left_out()
    {
        var term = new ConditionTerm { Function = "max", Arguments = [[new ConditionRow { Left = [new ConditionTerm { Path = "worb" }] }], [new ConditionRow { Left = [new ConditionTerm()] }]] };

        Assert.False(ConditionBuilder.IsComplete(term));
        Assert.Equal("a", ConditionBuilder.Text([new ConditionTerm { Path = "a" }, term]));
    }

    [Fact]
    public void A_pick_on_a_groups_empty_row_makes_a_group_number_or_name_row()
    {
        var kinds = ConditionBuilder.Kinds(_vocabulary, []);
        var aura = kinds.Single(k => k.Id == PropertyExpression.BuffScope).Properties!;

        var group = ConditionBuilder.RowFor(new ValuePick(ConditionBuilder.GroupKind), "or", true, _vocabulary, kinds);
        Assert.Equal("or", group.Join);
        Assert.True(group.Not);
        Assert.Empty(group.Items!);
        Assert.Null(group.Left);

        var number = ConditionBuilder.RowFor(new ValuePick(ConditionBuilder.NumberKind), "and", false, _vocabulary, kinds);
        Assert.Equal(0d, Assert.Single(number.Left!).Number);
        Assert.Null(number.Items);

        var name = ConditionBuilder.RowFor(new ValuePick(PropertyExpression.BuffScope, "chill"), "and", true, _vocabulary, kinds);
        Assert.Equal($"buff.chill.{aura[0]}", Assert.Single(name.Left!).Path);
        Assert.Equal($"not buff.chill.{aura[0]}", ConditionBuilder.Text([name]));
    }
}
