using FellowshipSim.Core.APL.Expressions;

namespace FellowshipSim.Core.APL;

public sealed record AplArgument(string Key, IAplExpression Value)
{
    public override string ToString() => $"{Key}={AplFormatter.Format(Value)}";
}

public sealed record AplActionLine(string List, string Name, IAplExpression? Condition, AplTargetIf? TargetIf, IReadOnlyList<AplArgument> Arguments)
{
    public const string DefaultList = "default";
    public const string ListPrefix = "actions";
    public const string ConditionKey = "if";
    public const string TargetIfKey = "target_if";
    public const string ListNameKey = "name";

    public const string UseOffGcdKey = "use_off_gcd";

    public const string UseWhileCastingKey = "use_while_casting";

    public const string InterruptIfKey = "interrupt_if";

    public const string InterruptImmediateKey = "interrupt_immediate";

    public const string TargetAllyKey = "target_ally";

    public IAplExpression? Argument(string key) =>
        Arguments.LastOrDefault(a => a.Key.Equals(key, StringComparison.OrdinalIgnoreCase))?.Value;

    public static string? ListOf(string prefix) =>
        prefix == ListPrefix ? DefaultList
            : prefix.StartsWith($"{ListPrefix}.") && prefix.Length > ListPrefix.Length + 1 ? prefix[(ListPrefix.Length + 1)..]
            : null;

    public static string PrefixOf(string list) => list == DefaultList ? ListPrefix : $"{ListPrefix}.{list}";

    public string? ListName =>
        Arguments.LastOrDefault(a => a.Key.Equals(ListNameKey, StringComparison.OrdinalIgnoreCase))?.Value is PropertyExpression list ? list.PropertyPath : null;

    public bool Flag(string key) =>
        Arguments.LastOrDefault(a => a.Key.Equals(key, StringComparison.OrdinalIgnoreCase))?.Value is ConstantExpression { Value: not 0 };

    public override string ToString()
    {
        string line = $"{PrefixOf(List)}+=/{Name}";
        foreach (var argument in Arguments)
        {
            line += $",{argument}";
        }
        if (TargetIf != null)
        {
            line += $",{TargetIfKey}={AplTargetIf.Prefix(TargetIf.Selection)}:{AplFormatter.Format(TargetIf.Expression)}";
        }
        if (Condition != null)
        {
            line += $",{ConditionKey}={AplFormatter.Format(Condition)}";
        }
        return line;
    }
}
