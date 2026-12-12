namespace FellowshipSim.Core.APL.Expressions;

public enum AplFunction
{
    Abs,
    Ceil,
    Floor,
    Round,
    Min,
    Max,
}

public static class AplFunctions
{
    public const int MinMaxLeastArguments = 2;

    public static IReadOnlyDictionary<string, AplFunction> ByName { get; } =
        Enum.GetValues<AplFunction>().ToDictionary(Name, f => f, StringComparer.OrdinalIgnoreCase);

    public static string Name(this AplFunction function) => function.ToString().ToLowerInvariant();

    public static int MinArguments(this AplFunction function) => function is AplFunction.Min or AplFunction.Max ? MinMaxLeastArguments : 1;

    public static int MaxArguments(this AplFunction function) => function is AplFunction.Min or AplFunction.Max ? int.MaxValue : 1;

    public static bool Takes(this AplFunction function, int count) => count >= function.MinArguments() && count <= function.MaxArguments();

    public static string ArgumentsText(this AplFunction function) =>
        function.MaxArguments() == 1 ? "1 argument" : $"{function.MinArguments()} or more arguments";

    public static double Apply(this AplFunction function, ReadOnlySpan<double> arguments)
    {
        switch (function)
        {
            case AplFunction.Abs: return Math.Abs(arguments[0]);
            case AplFunction.Ceil: return Math.Ceiling(arguments[0]);
            case AplFunction.Floor: return Math.Floor(arguments[0]);
            case AplFunction.Round: return Math.Round(arguments[0], MidpointRounding.AwayFromZero);
            case AplFunction.Min:
            {
                var min = arguments[0];
                for (var i = 1; i < arguments.Length; i++) min = Math.Min(min, arguments[i]);
                return min;
            }
            default:
            {
                var max = arguments[0];
                for (var i = 1; i < arguments.Length; i++) max = Math.Max(max, arguments[i]);
                return max;
            }
        }
    }

    public static AplDoc Doc(this AplFunction function) => function switch
    {
        AplFunction.Abs => new("abs(x)", "The value of x without its sign. Example: abs(-2.5) is 2.5."),
        AplFunction.Ceil => new("ceil(x)", "The smallest whole number that is x or more. Example: ceil(2.1) is 3."),
        AplFunction.Floor => new("floor(x)", "The largest whole number that is x or less. Example: floor(2.9) is 2."),
        AplFunction.Round => new("round(x)", "x rounded to the nearest whole number. A value halfway between two whole numbers goes away from 0. Example: round(2.5) is 3."),
        AplFunction.Min => new("min(a, b, ...)", "The smallest of the values. It takes 2 or more values."),
        AplFunction.Max => new("max(a, b, ...)", "The largest of the values. It takes 2 or more values."),
        _ => throw new ArgumentOutOfRangeException(nameof(function), function, null),
    };
}
