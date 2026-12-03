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
    private const int PrefixPrecedence = 6;

    private static int Precedence(BinaryOperator op) => op switch
    {
        BinaryOperator.Or => 1,
        BinaryOperator.And => 2,
        BinaryOperator.Equal or BinaryOperator.NotEqual or BinaryOperator.Less or BinaryOperator.LessEqual
            or BinaryOperator.Greater or BinaryOperator.GreaterEqual => 3,
        BinaryOperator.Add or BinaryOperator.Subtract => 4,
        BinaryOperator.Multiply or BinaryOperator.Divide or BinaryOperator.Modulo => 5,
        _ => throw new ArgumentOutOfRangeException(nameof(op), op, null)
    };

    private static int Precedence(IAplExpression expression) =>
        expression is BinaryOpExpression binary ? Precedence(binary.Operator) : PrefixPrecedence;

    private static string Symbol(BinaryOperator op, AplOperatorStyle style) => (op, style) switch
    {
        (BinaryOperator.And, AplOperatorStyle.Words) => "and",
        (BinaryOperator.Or, AplOperatorStyle.Words) => "or",
        _ => op.Symbol()
    };

    public static string Prefix(UnaryOperator op, AplOperatorStyle style) =>
        op == UnaryOperator.Not && style == AplOperatorStyle.Words ? "not " : op.Symbol();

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
