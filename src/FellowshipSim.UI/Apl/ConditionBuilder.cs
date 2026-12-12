using System.Globalization;
using FellowshipSim.Core.APL;
using FellowshipSim.Core.APL.Expressions;

namespace FellowshipSim.UI.Apl;

public static class ConditionBuilder
{
    public static readonly IReadOnlyList<string> Comparisons =
        [.. new[] { BinaryOperator.GreaterEqual, BinaryOperator.Greater, BinaryOperator.Equal, BinaryOperator.NotEqual, BinaryOperator.LessEqual, BinaryOperator.Less }.Select(o => o.Symbol())];

    public static readonly IReadOnlyList<string> Operators =
        [.. new[] { BinaryOperator.Add, BinaryOperator.Subtract, BinaryOperator.Multiply, BinaryOperator.Divide, BinaryOperator.Modulo }.Select(o => o.Symbol())];

    public static readonly IReadOnlyList<string> Prefixes = [.. Enum.GetValues<UnaryOperator>().Select(o => o.Symbol())];

    public const string ResourceKind = "resource";
    public const string NamedKind = "named";
    public const string ActionValueKind = "action_value";
    public const string NumberKind = "number";
    public const string MemberKind = PropertyExpression.MemberScope;
    public const string MemberBuffKind = "member_buff";
    public const string GroupKind = "group";
    public const string FunctionKind = "function";
    public const string PrefixKind = "prefix";

    public const string CurrentProperty = "current";
    public const string DeficitProperty = "deficit";

    private const int ScopePart = 0;
    private const int NamePart = 1;
    private const int PropertyPart = 2;
    private const int MemberBuffNamePart = 2;
    private const int MemberBuffPropertyPart = 3;
    private const int MemberBuffPartCount = 4;
    private const int MemberPartCount = 2;
    private const int ScopedPropertyPartCount = 3;
    private const int NamedPartCount = 2;

    public static IReadOnlyList<ConditionKind> Kinds(AplVocabulary vocabulary, IReadOnlyList<string> variables)
    {
        var scopeNames = vocabulary.ScopeNames;
        var activeDot = PropertyExpression.ScopeDocs[PropertyExpression.ActiveDotScope];
        var variable = PropertyExpression.ScopeDocs[PropertyExpression.VariableScope];
        var prev = PropertyExpression.ScopeDocs[PropertyExpression.PrevScope];
        var prevGcd = PropertyExpression.ScopeDocs[PropertyExpression.PrevGcdScope];
        var member = PropertyExpression.ScopeDocs[PropertyExpression.MemberScope];
        var memberBuff = PropertyExpression.ScopeDocs[PropertyExpression.MemberBuffScope];
        return
        [
            .. vocabulary.Scopes.Select(scope => new ConditionKind(scope.Key, PropertyExpression.ScopeDocs[scope.Key].Label, scope.Key switch
            {
                PropertyExpression.BuffScope => AplTokenKind.Buff,
                PropertyExpression.DebuffScope or PropertyExpression.DotScope => AplTokenKind.Debuff,
                PropertyExpression.CooldownScope or PropertyExpression.ActionScope or PropertyExpression.ChannelScope => AplTokenKind.Cooldown,
                _ => AplTokenKind.Named,
            }, scopeNames[scope.Key], [.. scope.Value, .. AggregateProperties(scope.Key)], Description: PropertyExpression.ScopeDocs[scope.Key].Description)),
            new ConditionKind(ResourceKind, Resource.Label, AplTokenKind.Resource, vocabulary.Resources, [CurrentProperty, DeficitProperty], Description: Resource.Description),
            new ConditionKind(NamedKind, FightValue.Label, AplTokenKind.Named,
                [.. vocabulary.Named.Select(n => Described(n, PropertyExpression.Named[n].Doc)), .. vocabulary.NumberedExamples.Select(n => Described(n, PropertyExpression.NamedDoc(n)!))],
                Description: FightValue.Description),
            new ConditionKind(MemberKind, member.Label, AplTokenKind.Named,
                vocabulary.MemberValues.Select(n => Described(n, PropertyExpression.MemberValues[n].Doc)).ToList(), Description: member.Description),
            new ConditionKind(MemberBuffKind, memberBuff.Label, AplTokenKind.Buff, vocabulary.Auras, vocabulary.MemberAuraProperties, Description: memberBuff.Description),
            new ConditionKind(ActionValueKind, ThisAction.Label, AplTokenKind.Named,
                vocabulary.ActionValues.Select(n => Described(n, PropertyExpression.ActionValueDoc(n)!)).ToList(),
                Description: ThisAction.Description),
            .. vocabulary.BuildNames.Select(scope => new ConditionKind(scope.Key, PropertyExpression.BuildScopes[scope.Key].Doc.Label, AplTokenKind.Named, scope.Value,
                MatchesStart: scope.Key == PropertyExpression.WeaponScope, Description: PropertyExpression.BuildScopes[scope.Key].Doc.Description)),
            new ConditionKind(PropertyExpression.ActiveDotScope, activeDot.Label, AplTokenKind.Debuff, vocabulary.Auras, Description: activeDot.Description),
            new ConditionKind(PropertyExpression.VariableScope, variable.Label, AplTokenKind.Named, variables.Select(n => new AplName(n, n)).ToList(),
                Description: variable.Description),
            new ConditionKind(PropertyExpression.PrevScope, prev.Label, AplTokenKind.Cooldown, vocabulary.Abilities, Description: prev.Description),
            new ConditionKind(PropertyExpression.PrevGcdScope, prevGcd.Label, AplTokenKind.Cooldown, vocabulary.Abilities, Description: prevGcd.Description),
        ];
    }

    private static AplName Described(string slug, AplDoc doc) => new(slug, doc.Label, doc.Description);

    public static string AggregateProperty(AplEnemyAggregate aggregate) => $"{aggregate.Prefix()}:{AplEnemyAggregates.Property}";

    private static IEnumerable<string> AggregateProperties(string kind) =>
        IsDebuffKind(kind) ? Enum.GetValues<AplEnemyAggregate>().Select(AggregateProperty) : [];

    private static bool IsDebuffKind(string kind) => kind is PropertyExpression.DebuffScope or PropertyExpression.DotScope;

    private static AplEnemyAggregate? AggregateOf(string? property) =>
        Enum.GetValues<AplEnemyAggregate>().Cast<AplEnemyAggregate?>().FirstOrDefault(a => AggregateProperty(a!.Value) == property);

    public static readonly AplDoc Resource = new("Resource", "A resource of the hero. Write its name alone or after resource.");

    public static readonly AplDoc FightValue = new("Fight value", "A value of the fight or of the hero. Write its full path.");

    public static readonly AplDoc ThisAction = new("This action", "A value of the ability of this action. Write it with no scope.");

    public static AplDoc? PropertyDoc(string kind, string property) =>
        IsDebuffKind(kind) && AggregateOf(property) is { } aggregate ? aggregate.Doc().Doc
        : kind == ResourceKind
        ? property switch
        {
            CurrentProperty => PropertyExpression.ResourceCurrent,
            DeficitProperty => PropertyExpression.ResourceDeficit,
            _ => null,
        }
        : PropertyExpression.PropertyDoc(kind == MemberBuffKind ? PropertyExpression.MemberBuffScope : kind, property);

    public static IReadOnlyList<string> Variables(IEnumerable<ActionList> lists) =>
        lists.SelectMany(l => l.Actions)
            .Where(a => a.Ability == AplVariable.ActionName)
            .Select(a => a.Variable?.Name.Trim())
            .OfType<string>()
            .Where(AplDocument.IsName)
            .Distinct()
            .ToList();

    public static PathParts SplitPath(AplVocabulary vocabulary, string path)
    {
        var colon = path.IndexOf(':');
        if (colon > 0 && AplEnemyAggregates.ByPrefix.TryGetValue(path[..colon], out var aggregate))
        {
            var inner = SplitPath(vocabulary, path[(colon + 1)..]);
            return IsDebuffKind(inner.Kind) && inner.Property == AplEnemyAggregates.Property
                ? inner with { Property = AggregateProperty(aggregate) }
                : new PathParts(NamedKind, path);
        }
        if (PropertyExpression.NumberedOf(path) != null) return new PathParts(NamedKind, path);
        var parts = path.Split('.');
        if (parts.Length == MemberBuffPartCount && parts[ScopePart] == PropertyExpression.MemberScope && parts[NamePart] == PropertyExpression.BuffScope)
        {
            return new PathParts(MemberBuffKind, parts[MemberBuffNamePart], parts[MemberBuffPropertyPart]);
        }
        if (parts.Length >= MemberPartCount && parts[ScopePart] == PropertyExpression.MemberScope) return new PathParts(MemberKind, string.Join(".", parts[1..]));
        if (parts.Length >= ScopedPropertyPartCount && vocabulary.Scopes.ContainsKey(parts[ScopePart])) return new PathParts(parts[ScopePart], parts[NamePart], string.Join(".", parts[PropertyPart..]));
        if (parts.Length == NamedPartCount && IsNameScope(vocabulary, parts[ScopePart])) return new PathParts(parts[ScopePart], parts[NamePart]);
        var resource = path.StartsWith(vocabulary.ResourcePrefix, StringComparison.Ordinal) ? path[vocabulary.ResourcePrefix.Length..] : path;
        var deficit = resource.EndsWith(vocabulary.DeficitSuffix, StringComparison.Ordinal);
        if (deficit) resource = resource[..^vocabulary.DeficitSuffix.Length];
        if (vocabulary.Resources.Any(r => r.Slug == resource)) return new PathParts(ResourceKind, resource, deficit ? DeficitProperty : CurrentProperty);
        if (vocabulary.ActionValues.Contains(path)) return new PathParts(ActionValueKind, path);
        return new PathParts(NamedKind, path);
    }

    public static string JoinPath(AplVocabulary vocabulary, PathParts parts) => parts.Kind switch
    {
        _ when IsDebuffKind(parts.Kind) && AggregateOf(parts.Property) is { } aggregate =>
            $"{aggregate.Prefix()}:{parts.Kind}.{parts.Name}.{AplEnemyAggregates.Property}",
        _ when vocabulary.Scopes.ContainsKey(parts.Kind) => $"{parts.Kind}.{parts.Name}.{parts.Property}",
        MemberBuffKind => $"{PropertyExpression.MemberBuffScope}.{parts.Name}.{parts.Property}",
        MemberKind => $"{PropertyExpression.MemberScope}.{parts.Name}",
        _ when IsNameScope(vocabulary, parts.Kind) => $"{parts.Kind}.{parts.Name}",
        ResourceKind when parts.Property == DeficitProperty => parts.Name + vocabulary.DeficitSuffix,
        _ => parts.Name,
    };

    private static bool IsNameScope(AplVocabulary vocabulary, string scope) =>
        vocabulary.BuildNames.ContainsKey(scope) || scope is PropertyExpression.ActiveDotScope or PropertyExpression.VariableScope or PropertyExpression.PrevScope
            or PropertyExpression.PrevGcdScope;

    public static bool IsComplete(ConditionRow row) => row.Items is { } items ? items.Any(IsComplete) : row.Left is { } left && left.Any(IsComplete);

    public static bool IsComplete(ConditionTerm term) =>
        term.Arguments is { } arguments ? arguments.All(a => a.Any(IsComplete))
        : term.Items is { } items ? items.Any(IsComplete)
        : !string.IsNullOrEmpty(term.Path) || term.Number != null;

    public static void Apply(ConditionTerm term, ValuePick pick, AplVocabulary vocabulary, IReadOnlyList<ConditionKind> kinds)
    {
        if (pick.Prefix != null)
        {
            term.Prefix = pick.Prefix + term.Prefix;
            return;
        }
        if (pick.Kind == NumberKind)
        {
            SetValue(term, number: 0);
            return;
        }
        if (pick.Kind == GroupKind)
        {
            var held = term.Clone();
            held.Operator = null;
            held.Prefix = null;
            SetValue(term, items: [new ConditionRow { Left = [held] }]);
            return;
        }
        if (pick.Kind == FunctionKind)
        {
            var function = AplFunctions.ByName[pick.Name!];
            List<List<ConditionRow>> arguments;
            if (term.Arguments is { } kept)
            {
                arguments = kept.Take(function.MaxArguments()).ToList();
            }
            else
            {
                var argument = term.Clone();
                argument.Operator = null;
                argument.Prefix = null;
                arguments = [[new ConditionRow { Left = [argument] }]];
            }
            while (arguments.Count < function.MinArguments()) arguments.Add(NumberArgument());
            SetValue(term, function: function.Name(), arguments: arguments);
            return;
        }
        var kind = kinds.First(k => k.Id == pick.Kind);
        var property = !string.IsNullOrEmpty(term.Path) && SplitPath(vocabulary, term.Path) is { } current && current.Kind == kind.Id
                           && kind.Properties?.Contains(current.Property!) == true
            ? current.Property
            : kind.Properties?.FirstOrDefault();
        SetValue(term, path: JoinPath(vocabulary, new PathParts(kind.Id, pick.Name ?? "", property)));
    }

    private static void SetValue(ConditionTerm term, string? path = null, double? number = null, List<ConditionRow>? items = null,
        string? function = null, List<List<ConditionRow>>? arguments = null) =>
        (term.Path, term.Number, term.Items, term.Function, term.Arguments) = (path, number, items, function, arguments);

    private static List<ConditionRow> NumberArgument() => [new ConditionRow { Left = [new ConditionTerm { Number = 0 }] }];

    public static ConditionRow RowFor(ValuePick pick, string join, bool not, AplVocabulary vocabulary, IReadOnlyList<ConditionKind> kinds) => pick.Kind switch
    {
        GroupKind => new ConditionRow { Join = join, Not = not, Items = [] },
        NumberKind => new ConditionRow { Join = join, Not = not, Left = [new ConditionTerm { Number = 0 }] },
        FunctionKind => new ConditionRow
        {
            Join = join, Not = not,
            Left =
            [
                new ConditionTerm
                {
                    Function = pick.Name,
                    Arguments = Enumerable.Range(0, AplFunctions.ByName[pick.Name!].MinArguments()).Select(_ => NumberArgument()).ToList(),
                },
            ],
        },
        _ => new ConditionRow
        {
            Join = join, Not = not,
            Left = [new ConditionTerm { Path = JoinPath(vocabulary, new PathParts(pick.Kind, pick.Name ?? "", kinds.First(k => k.Id == pick.Kind).Properties?.FirstOrDefault())) }],
        },
    };

    public static IEnumerable<ConditionRow> Groups(IEnumerable<ConditionRow> rows) => rows.SelectMany(row =>
        row.Items is { } items
            ? Groups(items).Prepend(row)
            : (row.Left ?? []).Concat(row.Comparisons.SelectMany(c => c.Terms)).SelectMany(TermGroups));

    private static IEnumerable<ConditionRow> TermGroups(ConditionTerm term) =>
        term.Items is { } inner ? Groups(inner) : term.Arguments is { } arguments ? arguments.SelectMany(Groups) : [];

    public static string Text(IReadOnlyList<ConditionRow> rows) =>
        string.Concat(rows.Where(IsComplete).Select((row, i) =>
        {
            var compared = row.Items == null && row.Comparisons.Count > 0;
            var value = row.Items is { } items
                ? $"({Text(items)})"
                : Text(row.Left!) + string.Concat(row.Comparisons.Select(c =>
                    $" {c.Comparison} {(c.Terms.Any(IsComplete) ? Text(c.Terms) : Number(0))}"));
            var negated = !row.Not ? value : compared || row.Left?.Count(IsComplete) > 1 ? $"not ({value})" : $"not {value}";
            return i == 0 ? negated : $" {(string.IsNullOrEmpty(row.Join) ? "and" : row.Join)} {negated}";
        }));

    public static string Text(IReadOnlyList<ConditionTerm> terms) =>
        string.Concat(terms.Where(IsComplete).Select((term, i) =>
        {
            var value = term.Arguments is { } arguments ? $"{term.Function}({string.Join(", ", arguments.Select(Text))})"
                : term.Items is { } items ? $"({Text(items)})"
                : !string.IsNullOrEmpty(term.Path) ? term.Path
                : Number(term.Number!.Value);
            var prefixed = string.Concat(PrefixOperators(term.Prefix).Select(op => AplFormatter.Prefix(op, AplOperatorStyle.Words))) + value;
            return i == 0 ? prefixed : $" {(string.IsNullOrEmpty(term.Operator) ? "+" : term.Operator)} {prefixed}";
        }));

    public static IEnumerable<UnaryOperator> PrefixOperators(string? prefix) =>
        (prefix ?? "").Select(symbol => Enum.GetValues<UnaryOperator>().First(op => op.Symbol() == symbol.ToString()));

    public static string PrefixLabel(string prefix) =>
        string.Join(" ", PrefixOperators(prefix).Select(op => AplFormatter.Prefix(op, AplOperatorStyle.Words).Trim()));

    public static string Number(double value) => value.ToString("R", CultureInfo.InvariantCulture);

    public static bool Knows(ConditionKind kind, string name) =>
        kind.Names.Any(n => kind.MatchesStart ? n.Slug.StartsWith(name, StringComparison.Ordinal) : n.Slug == name)
        || (kind.Id == NamedKind && PropertyExpression.NumberedOf(name) != null);

    public static AplName? Listed(ConditionKind kind, string slug) =>
        kind.Names.FirstOrDefault(n => n.Slug == slug)
        ?? (kind.Id == NamedKind && PropertyExpression.NamedDoc(slug) is { } doc ? Described(slug, doc) : null);

    public static string NameLabel(ConditionKind kind, AplName name) =>
        kind.Names.Count(other => other.Name == name.Name) > 1 ? $"{name.Name} ({name.Slug})" : name.Name;
}
