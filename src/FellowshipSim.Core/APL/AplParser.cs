using System.Globalization;
using FellowshipSim.Core.APL.Expressions;
using Superpower;
using Superpower.Model;
using Superpower.Parsers;
using Superpower.Tokenizers;

namespace FellowshipSim.Core.APL;

public static class AplParser
{
    private const string AlternateEqualSymbol = "==";

    public const string AppendSymbol = "+=";

    private readonly record struct ParsedArgument(string Key, AplTargetSelection? Selection, IAplExpression Value);

    private readonly record struct ListActionLine(int LineNumber, AplAction Action);

    internal static readonly HashSet<string> SkippedActions = ["snapshot_stats"];

    private static readonly TextParser<TextSpan> Word = Span.WithAll(c => char.IsLetterOrDigit(c) || c is '_' or '.');

    private static bool IsNumber(string text) => double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out _);

    private static TextParser<TextSpan> Keyword(string keyword) =>
        Word.Where(w => w.ToStringValue().Equals(keyword, StringComparison.OrdinalIgnoreCase), keyword);

    private static readonly Tokenizer<AplToken> Tokenizer = new TokenizerBuilder<AplToken>()
        .Ignore(Span.WhiteSpace)
        .Match(Character.EqualTo('('), AplToken.LParen)
        .Match(Character.EqualTo(')'), AplToken.RParen)
        .Match(Character.EqualTo('&'), AplToken.And)
        .Match(Character.EqualTo('|'), AplToken.Or)
        .Match(Span.EqualTo(AplOperatorSymbols.NotEqualSymbol), AplToken.NotEqual)
        .Match(Character.EqualTo('!'), AplToken.Not)
        .Match(Character.EqualTo('-'), AplToken.Minus)
        .Match(Character.EqualTo('*'), AplToken.Star)
        .Match(Span.EqualTo(AplOperatorSymbols.ModuloSymbol), AplToken.DoublePercent)
        .Match(Character.EqualTo('%'), AplToken.Percent)
        .Match(Span.EqualTo(AlternateEqualSymbol), AplToken.Equal)
        .Match(Character.EqualTo('='), AplToken.Equal)
        .Match(Span.EqualTo(AplOperatorSymbols.LessEqualSymbol), AplToken.LessEqual)
        .Match(Character.EqualTo('<'), AplToken.Less)
        .Match(Span.EqualTo(AplOperatorSymbols.GreaterEqualSymbol), AplToken.GreaterEqual)
        .Match(Character.EqualTo('>'), AplToken.Greater)
        .Match(Span.EqualTo(AppendSymbol), AplToken.PlusEqual)
        .Match(Character.EqualTo('+'), AplToken.Plus)
        .Match(Character.EqualTo('/'), AplToken.Slash)
        .Match(Character.EqualTo(','), AplToken.Comma)
        .Match(Character.EqualTo(':'), AplToken.Colon)
        .Match(Word.Where(w => IsNumber(w.ToStringValue()), "number"), AplToken.Number)
        .Match(Keyword(AplOperatorSymbols.AndWord), AplToken.And)
        .Match(Keyword(AplOperatorSymbols.OrWord), AplToken.Or)
        .Match(Keyword(AplOperatorSymbols.NotWord), AplToken.Not)
        .Match(Word, AplToken.Identifier)
        .Build();

    private static BinaryOperator? InfixOperator(AplToken kind) => kind switch
    {
        AplToken.Or => BinaryOperator.Or,
        AplToken.And => BinaryOperator.And,
        AplToken.Plus => BinaryOperator.Add,
        AplToken.Minus => BinaryOperator.Subtract,
        AplToken.Star => BinaryOperator.Multiply,
        AplToken.Percent => BinaryOperator.Divide,
        AplToken.DoublePercent => BinaryOperator.Modulo,
        AplToken.Equal => BinaryOperator.Equal,
        AplToken.NotEqual => BinaryOperator.NotEqual,
        AplToken.Less => BinaryOperator.Less,
        AplToken.LessEqual => BinaryOperator.LessEqual,
        AplToken.Greater => BinaryOperator.Greater,
        AplToken.GreaterEqual => BinaryOperator.GreaterEqual,
        _ => null
    };

    private static UnaryOperator? PrefixOperator(AplToken kind) => kind switch
    {
        AplToken.Not => UnaryOperator.Not,
        AplToken.Minus => UnaryOperator.Minus,
        _ => null
    };

    private static IAplExpression Binary(BinaryOperator binaryOperator, IAplExpression left, IAplExpression right) =>
        new BinaryOpExpression(left, binaryOperator, right);

    private static TokenListParser<AplToken, IAplExpression> Level(TokenListParser<AplToken, IAplExpression> operand, params BinaryOperator[] operators) =>
        Parse.Chain(
            Token.Matching<AplToken>(kind => InfixOperator(kind) is { } binaryOperator && operators.Contains(binaryOperator), string.Join(" or ", operators.Select(o => $"`{o.Symbol()}`")))
                .Select(t => InfixOperator(t.Kind)!.Value),
            operand,
            Binary);

    private static readonly TokenListParser<AplToken, IAplExpression> Constant =
        Token.EqualTo(AplToken.Number)
            .Select(t => (IAplExpression)new ConstantExpression(double.Parse(t.ToStringValue(), NumberStyles.Float, CultureInfo.InvariantCulture)));

    private static readonly TokenListParser<AplToken, string?> Aggregate =
        (from name in Token.EqualTo(AplToken.Identifier).Where(t => AplEnemyAggregates.ByPrefix.ContainsKey(t.ToStringValue()), "`min` or `max`")
         from colon in Token.EqualTo(AplToken.Colon)
         select (string?)$"{name.ToStringValue()}:").Try().OptionalOrDefault();

    private static readonly TokenListParser<AplToken, IAplExpression> Property =
        from aggregate in Aggregate
        from path in Token.EqualTo(AplToken.Identifier)
        select (IAplExpression)new PropertyExpression(aggregate + path.ToStringValue());

    private static readonly TokenListParser<AplToken, IAplExpression> Group =
        Parse.Ref(() => Expression!).Between(Token.EqualTo(AplToken.LParen), Token.EqualTo(AplToken.RParen))
            .Select(inner => (IAplExpression)new GroupExpression(inner));

    private static readonly TokenListParser<AplToken, IAplExpression> Call =
        (from name in Token.EqualTo(AplToken.Identifier).Where(t => AplFunctions.ByName.ContainsKey(t.ToStringValue()), "function")
         from open in Token.EqualTo(AplToken.LParen)
         select AplFunctions.ByName[name.ToStringValue()]).Try()
        .Then(function =>
            (from arguments in Parse.Ref(() => Expression!).ManyDelimitedBy(Token.EqualTo(AplToken.Comma))
             from close in Token.EqualTo(AplToken.RParen)
             select arguments)
            .Where(arguments => function.Takes(arguments.Length), $"`{function.Name()}` with {function.ArgumentsText()}")
            .Select(arguments => (IAplExpression)new FunctionExpression(function, arguments)));

    private static readonly TokenListParser<AplToken, IAplExpression> Prefixed =
        from unaryOperator in Token.Matching<AplToken>(kind => PrefixOperator(kind) is not null, "prefix operator").Select(t => PrefixOperator(t.Kind)!.Value)
        from operand in Parse.Ref(() => Primary!)
        select (IAplExpression)new UnaryOpExpression(unaryOperator, operand);

    private static readonly TokenListParser<AplToken, IAplExpression> Primary =
        Prefixed.Or(Group).Or(Constant).Or(Call).Or(Property);

    private static readonly TokenListParser<AplToken, IAplExpression> Product =
        Level(Primary, BinaryOperator.Multiply, BinaryOperator.Divide, BinaryOperator.Modulo);

    private static readonly TokenListParser<AplToken, IAplExpression> Sum =
        Level(Product, BinaryOperator.Add, BinaryOperator.Subtract);

    private static readonly TokenListParser<AplToken, IAplExpression> Comparison = Level(Sum,
        BinaryOperator.Equal, BinaryOperator.NotEqual, BinaryOperator.Less, BinaryOperator.LessEqual, BinaryOperator.Greater, BinaryOperator.GreaterEqual);

    private static readonly TokenListParser<AplToken, IAplExpression> Conjunction = Level(Comparison, BinaryOperator.And);

    private static readonly TokenListParser<AplToken, IAplExpression> Expression = Level(Conjunction, BinaryOperator.Or);

    private static readonly TokenListParser<AplToken, string> ListPrefix =
        (from list in Token.EqualTo(AplToken.Identifier).Where(t => AplActionLine.ListOf(t.ToStringValue()) != null, "`actions` or `actions.<list>`")
         from assign in Token.EqualTo(AplToken.Equal).Or(Token.EqualTo(AplToken.PlusEqual))
         from slash in Token.EqualTo(AplToken.Slash).OptionalOrDefault()
         select AplActionLine.ListOf(list.ToStringValue())!).Try();

    private static readonly TokenListParser<AplToken, AplTargetSelection> Selection =
        (from name in Token.Matching<AplToken>(kind => kind == AplToken.Identifier, "target selection")
             .Where(t => Enum.TryParse<AplTargetSelection>(t.ToStringValue(), ignoreCase: true, out _), "`first`, `min` or `max`")
         from colon in Token.EqualTo(AplToken.Colon)
         select Enum.Parse<AplTargetSelection>(name.ToStringValue(), ignoreCase: true)).Try();

    private static readonly TokenListParser<AplToken, ParsedArgument> Argument =
        from comma in Token.EqualTo(AplToken.Comma)
        from key in Token.EqualTo(AplToken.Identifier)
        from equal in Token.EqualTo(AplToken.Equal)
        from selection in key.ToStringValue().Equals(AplActionLine.TargetIfKey, StringComparison.OrdinalIgnoreCase)
            ? Selection.Select(s => (AplTargetSelection?)s).OptionalOrDefault()
            : Parse.Return<AplToken, AplTargetSelection?>(null)
        from value in Expression
        select new ParsedArgument(key.ToStringValue(), selection, value);

    private static readonly TokenListParser<AplToken, AplActionLine> ActionLine =
        (from list in ListPrefix.OptionalOrDefault(AplActionLine.DefaultList)
         from name in Token.EqualTo(AplToken.Identifier)
         from arguments in Argument.Many()
         select new AplActionLine(
             list,
             name.ToStringValue(),
             arguments.LastOrDefault(a => a.Key.Equals(AplActionLine.ConditionKey, StringComparison.OrdinalIgnoreCase)).Value,
             arguments.Where(a => a.Key.Equals(AplActionLine.TargetIfKey, StringComparison.OrdinalIgnoreCase))
                 .Select(a => new AplTargetIf(a.Selection ?? AplTargetSelection.First, a.Value))
                 .LastOrDefault(),
             arguments.Where(a => !a.Key.Equals(AplActionLine.ConditionKey, StringComparison.OrdinalIgnoreCase)
                                  && !a.Key.Equals(AplActionLine.TargetIfKey, StringComparison.OrdinalIgnoreCase))
                 .Select(a => new AplArgument(a.Key, a.Value))
                 .ToList())).AtEnd();

    public static AplActionLists ParseScript(string script)
    {
        var lists = new Dictionary<string, List<AplAction>>();
        var listActions = new List<ListActionLine>();
        using var reader = new StringReader(script);
        string? line;
        var lineNumber = 0;

        while ((line = reader.ReadLine()) != null)
        {
            lineNumber++;
            var trimmed = line.Trim();
            if (string.IsNullOrEmpty(trimmed) || trimmed.StartsWith('#'))
                continue;

            AplActionLine syntax;
            AplAction? action;
            try
            {
                syntax = ParseActionSyntax(trimmed);
                action = ToAction(syntax, trimmed);
            }
            catch (ParseException exception)
            {
                throw new ParseException($"APL line {lineNumber}: {exception.Message}", exception.ErrorPosition, exception);
            }

            if (action == null) continue;
            action.LineNumber = lineNumber;
            if (!lists.TryGetValue(syntax.List, out var actions))
            {
                lists[syntax.List] = actions = [];
            }
            actions.Add(action);
            if (action.ListAction != null) listActions.Add(new ListActionLine(lineNumber, action));
        }

        foreach (var (number, action) in listActions)
        {
            if (!lists.ContainsKey(action.ListName!))
            {
                throw new ParseException($"APL line {number}: no action list named `{action.ListName}`.", Position.Empty);
            }
        }
        return new AplActionLists(lists);
    }

    public static AplAction? ParseActionLine(string line) => ToAction(ParseActionSyntax(line), line);

    private static AplAction? ToAction(AplActionLine syntax, string line)
    {
        if (SkippedActions.Contains(syntax.Name))
            return null;

        if (syntax.Name == AplVariable.ActionName)
        {
            return new AplAction { AbilityName = syntax.Name, Condition = syntax.Condition, Variable = ToVariable(syntax), RawLine = line };
        }

        if (syntax.Name == AplSwitchTarget.ActionName)
        {
            if (syntax.TargetIf == null)
            {
                throw new ParseException($"`{syntax.Name}` needs `{AplActionLine.TargetIfKey}=<expression>`.", Position.Empty);
            }
            return new AplAction { AbilityName = syntax.Name, Condition = syntax.Condition, TargetIf = syntax.TargetIf, SwitchTarget = true, RawLine = line };
        }

        var listAction = AplListActions.Parse(syntax.Name);
        if (listAction != null && syntax.ListName == null)
        {
            throw new ParseException($"`{syntax.Name}` needs `{AplActionLine.ListNameKey}=<list>`.", Position.Empty);
        }

        return new AplAction
        {
            AbilityName = syntax.Name,
            Condition = listAction == null ? OfAction(syntax.Condition, syntax.Name) : syntax.Condition,
            TargetIf = listAction == null && syntax.TargetIf is { } targetIf
                ? targetIf with { Expression = OfAction(targetIf.Expression, syntax.Name)! }
                : syntax.TargetIf,
            ListAction = listAction,
            ListName = listAction != null ? syntax.ListName : null,
            UseOffGcd = listAction == null && syntax.Flag(AplActionLine.UseOffGcdKey),
            UseWhileCasting = listAction == null && syntax.Flag(AplActionLine.UseWhileCastingKey),
            InterruptIf = listAction == null ? OfAction(syntax.Argument(AplActionLine.InterruptIfKey), syntax.Name) : null,
            InterruptImmediate = listAction == null && syntax.Flag(AplActionLine.InterruptImmediateKey),
            TargetAlly = listAction == null && syntax.Flag(AplActionLine.TargetAllyKey),
            RawLine = line
        };
    }

    private static AplVariable ToVariable(AplActionLine syntax)
    {
        IAplExpression? Argument(string key) =>
            syntax.Arguments.LastOrDefault(a => a.Key.Equals(key, StringComparison.OrdinalIgnoreCase))?.Value;

        if (Argument(AplVariable.NameKey) is not PropertyExpression name)
        {
            throw new ParseException($"`{AplVariable.ActionName}` needs `{AplVariable.NameKey}=<variable>`.", Position.Empty);
        }
        var variableOperation = AplVariableOp.Set;
        if (Argument(AplVariable.OpKey) is { } operationArgument
            && !(operationArgument is PropertyExpression operationName && Enum.TryParse(operationName.PropertyPath, ignoreCase: true, out variableOperation)))
        {
            throw new ParseException($"`{AplVariable.OpKey}=` is one of {string.Join(", ", Enum.GetNames<AplVariableOp>().Select(n => n.ToLowerInvariant()))}.", Position.Empty);
        }
        var value = Argument(AplVariable.ValueKey);
        if (value == null && variableOperation != AplVariableOp.Reset)
        {
            throw new ParseException($"`{AplVariable.ActionName}` needs `{AplVariable.ValueKey}=<expression>`.", Position.Empty);
        }
        var @default = Argument(AplVariable.DefaultKey) is ConstantExpression constant ? constant.Value : 0.0;
        return new AplVariable(name.PropertyPath, variableOperation, value, @default);
    }

    private static IAplExpression? OfAction(IAplExpression? expression, string ability) => expression switch
    {
        PropertyExpression property when PropertyExpression.OfAction(property.PropertyPath, ability) is { } path => new PropertyExpression(path),
        GroupExpression group => new GroupExpression(OfAction(group.Inner, ability)!),
        UnaryOpExpression unary => new UnaryOpExpression(unary.Operator, OfAction(unary.Operand, ability)!),
        BinaryOpExpression binary => new BinaryOpExpression(OfAction(binary.Left, ability)!, binary.Operator, OfAction(binary.Right, ability)!),
        FunctionExpression call => new FunctionExpression(call.Function, call.Arguments.Select(a => OfAction(a, ability)!).ToList()),
        _ => expression,
    };

    public static AplActionLine ParseActionSyntax(string line) => ActionLine.Parse(Tokenizer.Tokenize(line));

    public static IAplExpression ParseExpression(string text) => Expression.AtEnd().Parse(Tokenizer.Tokenize(text));

    public static Result<TokenList<AplToken>> Tokenize(string text) => Tokenizer.TryTokenize(text);
}
