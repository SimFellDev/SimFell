using System.Globalization;
using FellowshipSim.Core.APL.Expressions;

namespace FellowshipSim.Core.APL;

public enum AplOperatorStyle
{
    Symbols,
    Words,
}

public static class AplFormatter
{
    private const int OrPrecedence = 1;

    private const int AndPrecedence = 2;

    private const int ComparisonPrecedence = 3;

    private const int SumPrecedence = 4;

    private const int ProductPrecedence = 5;

    private const int PrefixPrecedence = 6;

    private static int Precedence(BinaryOperator binaryOperator) => binaryOperator switch
    {
        BinaryOperator.Or => OrPrecedence,
        BinaryOperator.And => AndPrecedence,
        BinaryOperator.Equal or BinaryOperator.NotEqual or BinaryOperator.Less or BinaryOperator.LessEqual
            or BinaryOperator.Greater or BinaryOperator.GreaterEqual => ComparisonPrecedence,
        BinaryOperator.Add or BinaryOperator.Subtract => SumPrecedence,
        BinaryOperator.Multiply or BinaryOperator.Divide or BinaryOperator.Modulo => ProductPrecedence,
        _ => throw new ArgumentOutOfRangeException(nameof(binaryOperator), binaryOperator, null)
    };

    private static int Precedence(IAplExpression expression) =>
        expression is BinaryOpExpression binary ? Precedence(binary.Operator) : PrefixPrecedence;

    private static string Symbol(BinaryOperator binaryOperator, AplOperatorStyle style) => binaryOperator switch
    {
        BinaryOperator.And when style == AplOperatorStyle.Words => AplOperatorSymbols.AndWord,
        BinaryOperator.Or when style == AplOperatorStyle.Words => AplOperatorSymbols.OrWord,
        _ => binaryOperator.Symbol()
    };

    public static string Prefix(UnaryOperator unaryOperator, AplOperatorStyle style) =>
        unaryOperator == UnaryOperator.Not && style == AplOperatorStyle.Words ? AplOperatorSymbols.NotWord + " " : unaryOperator.Symbol();

    public static string Format(IAplExpression expression, AplOperatorStyle style = AplOperatorStyle.Symbols) => expression switch
    {
        ConstantExpression constant => constant.Value.ToString(CultureInfo.InvariantCulture),
        PropertyExpression property => property.PropertyPath,
        GroupExpression group => $"({Format(group.Inner, style)})",
        FunctionExpression call => $"{call.Function.Name()}({string.Join(", ", call.Arguments.Select(a => Format(a, style)))})",
        UnaryOpExpression unary => Prefix(unary.Operator, style) + Wrap(unary.Operand, Precedence(unary.Operand) < PrefixPrecedence, style),
        BinaryOpExpression binary =>
            $"{Wrap(binary.Left, Precedence(binary.Left) < Precedence(binary.Operator), style)} {Symbol(binary.Operator, style)} " +
            Wrap(binary.Right, Precedence(binary.Right) <= Precedence(binary.Operator), style),
        _ => throw new ArgumentOutOfRangeException(nameof(expression), expression.GetType().Name, null)
    };

    private static string Wrap(IAplExpression expression, bool parenthesize, AplOperatorStyle style) =>
        parenthesize ? $"({Format(expression, style)})" : Format(expression, style);
}
