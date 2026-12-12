using FellowshipSim.Core.APL.Expressions;

namespace FellowshipSim.Core.APL;

public sealed record AplConditionItem(
    string? Join,
    bool Not,
    IReadOnlyList<AplTerm>? Left = null,
    IReadOnlyList<AplComparison>? Comparisons = null,
    IReadOnlyList<AplConditionItem>? Items = null);

public static class AplCondition
{
    public static IReadOnlyList<AplConditionItem> Rows(IAplExpression expression)
    {
        var rows = new List<AplConditionItem>();
        AddRows(expression, null, rows);
        return rows;
    }

    private static void AddRows(IAplExpression expression, string? join, List<AplConditionItem> rows)
    {
        if (expression is BinaryOpExpression { Operator: BinaryOperator.And or BinaryOperator.Or } logical)
        {
            AddRows(logical.Left, join, rows);
            AddRows(logical.Right, logical.Operator == BinaryOperator.And ? AplOperatorSymbols.AndWord : AplOperatorSymbols.OrWord, rows);
            return;
        }
        rows.Add(Row(expression, join));
    }

    private static AplConditionItem Row(IAplExpression expression, string? join)
    {
        switch (expression)
        {
            case BinaryOpExpression comparison when IsComparison(comparison.Operator):
                var comparisons = new List<AplComparison>();
                return new AplConditionItem(join, false, Compared(comparison, comparisons), comparisons);
            case UnaryOpExpression { Operator: UnaryOperator.Not, Operand: GroupExpression { Inner: BinaryOpExpression inner } }
                when IsComparison(inner.Operator) || IsArithmetic(inner.Operator):
                return Row(inner, join) with { Not = true };
            case UnaryOpExpression { Operator: UnaryOperator.Not } not when Row(not.Operand, join) is { Not: false } operand:
                return operand with { Not = true };
            case GroupExpression group:
                var items = new List<AplConditionItem>();
                AddRows(group.Inner, null, items);
                return new AplConditionItem(join, false, Items: items);
            default:
                return new AplConditionItem(join, false, Terms(expression));
        }
    }

    private static IReadOnlyList<AplTerm> Compared(IAplExpression expression, List<AplComparison> comparisons)
    {
        if (expression is not BinaryOpExpression comparison || !IsComparison(comparison.Operator)) return Terms(expression);
        var left = Compared(comparison.Left, comparisons);
        comparisons.Add(new AplComparison(comparison.Operator.Symbol(), Terms(comparison.Right)));
        return left;
    }

    private static IReadOnlyList<AplTerm> Terms(IAplExpression expression)
    {
        var terms = new List<AplTerm>();
        AddTerms(expression, null, terms);
        return terms;
    }

    private static void AddTerms(IAplExpression expression, string? operatorSymbol, List<AplTerm> terms)
    {
        if (expression is BinaryOpExpression arithmetic && IsArithmetic(arithmetic.Operator))
        {
            AddTerms(arithmetic.Left, operatorSymbol, terms);
            AddTerms(arithmetic.Right, arithmetic.Operator.Symbol(), terms);
            return;
        }
        terms.Add(Term(expression, operatorSymbol));
    }

    private static AplTerm Term(IAplExpression expression, string? operatorSymbol) => expression switch
    {
        _ when Number(expression) is { } value => new AplTerm(operatorSymbol, Number: value),
        PropertyExpression property => new AplTerm(operatorSymbol, Path: property.PropertyPath),
        GroupExpression group => new AplTerm(operatorSymbol, Items: Rows(group.Inner)),
        FunctionExpression call => new AplTerm(operatorSymbol, Function: call.Function.Name(), Arguments: call.Arguments.Select(Rows).ToList()),
        UnaryOpExpression unary => Prefixed(unary.Operator, Term(unary.Operand, operatorSymbol)),
        _ => throw new ArgumentOutOfRangeException(nameof(expression), expression.GetType().Name, null)
    };

    private static AplTerm Prefixed(UnaryOperator unaryOperator, AplTerm operand) => operand with { Prefix = unaryOperator.Symbol() + operand.Prefix };

    private static bool IsComparison(BinaryOperator binaryOperator) => binaryOperator is BinaryOperator.Equal or BinaryOperator.NotEqual
        or BinaryOperator.Less or BinaryOperator.LessEqual or BinaryOperator.Greater or BinaryOperator.GreaterEqual;

    private static bool IsArithmetic(BinaryOperator binaryOperator) => binaryOperator is BinaryOperator.Add or BinaryOperator.Subtract
        or BinaryOperator.Multiply or BinaryOperator.Divide or BinaryOperator.Modulo;

    private static double? Number(IAplExpression expression) => expression switch
    {
        ConstantExpression constant => constant.Value,
        UnaryOpExpression { Operator: UnaryOperator.Minus, Operand: ConstantExpression constant } => -constant.Value,
        _ => null
    };
}
