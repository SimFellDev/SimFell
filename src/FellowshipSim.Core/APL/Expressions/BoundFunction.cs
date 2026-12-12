namespace FellowshipSim.Core.APL.Expressions;

internal sealed class BoundFunction(AplFunction function, BoundExpression[] arguments) : BoundNumeric
{
    private const double RoundingMidpoint = 0.5;

    public override double EvaluateNumeric(SimulationContext ctx)
    {
        Span<double> values = stackalloc double[arguments.Length];
        for (var i = 0; i < values.Length; i++) values[i] = arguments[i].EvaluateNumeric(ctx);
        return function.Apply(values);
    }

    internal override double NumericAt(SimulationContext ctx, SimTime time)
    {
        Span<double> values = stackalloc double[arguments.Length];
        for (var i = 0; i < values.Length; i++) values[i] = arguments[i].NumericAt(ctx, time);
        return function.Apply(values);
    }

    private bool IsStep => function is AplFunction.Floor or AplFunction.Ceil or AplFunction.Round;

    private int Picked(SimulationContext ctx)
    {
        var picked = 0;
        var best = arguments[0].EvaluateNumeric(ctx);
        for (var i = 1; i < arguments.Length; i++)
        {
            var value = arguments[i].EvaluateNumeric(ctx);
            if (function == AplFunction.Min ? value < best : value > best) (picked, best) = (i, value);
        }
        return picked;
    }

    internal override bool IsLevel(SimulationContext ctx) => function switch
    {
        _ when IsStep => true,
        AplFunction.Abs => arguments[0].IsLevel(ctx),
        _ => arguments[Picked(ctx)].IsLevel(ctx),
    };

    internal override TimeCurve Curve(SimulationContext ctx) => function switch
    {
        _ when IsStep => TimeCurve.Constant(EvaluateNumeric(ctx)),
        AplFunction.Abs => arguments[0].EvaluateNumeric(ctx) < 0.0 ? -arguments[0].Curve(ctx) : arguments[0].Curve(ctx),
        _ => arguments[Picked(ctx)].Curve(ctx),
    };

    internal override SimTime Until(SimulationContext ctx)
    {
        var until = SimTime.Infinite;
        var level = true;
        foreach (var argument in arguments)
        {
            until = Crossing.Earlier(until, argument.Until(ctx));
            level &= argument.IsLevel(ctx);
        }
        if (level) return until;

        var roots = new List<double>();
        var span = Crossing.Later(ctx.CurrentTime, until).Milliseconds - (double)ctx.CurrentTime.Milliseconds;
        void Crossings(TimeCurve curve, double value)
        {
            Polynomial.Roots(curve.NumeratorLess(value), -1.0, span, roots);
            Polynomial.Roots(curve.Denominator, -1.0, span, roots);
        }

        switch (function)
        {
            case AplFunction.Abs:
                Crossings(arguments[0].Curve(ctx), 0.0);
                break;
            case AplFunction.Floor or AplFunction.Ceil or AplFunction.Round:
                var curve = arguments[0].Curve(ctx);
                var value = arguments[0].EvaluateNumeric(ctx);
                var whole = function == AplFunction.Round ? Math.Round(value, MidpointRounding.AwayFromZero) : Math.Floor(value);
                var low = function == AplFunction.Round ? whole - RoundingMidpoint : function == AplFunction.Ceil ? Math.Ceiling(value) - 1.0 : whole;
                var high = function == AplFunction.Round ? whole + RoundingMidpoint : function == AplFunction.Ceil ? Math.Ceiling(value) : whole + 1.0;
                Crossings(curve, low);
                Crossings(curve, high);
                break;
            default:
                var picked = Picked(ctx);
                var pickedCurve = arguments[picked].Curve(ctx);
                for (var i = 0; i < arguments.Length; i++)
                {
                    if (i != picked) Crossings(pickedCurve - arguments[i].Curve(ctx), 0.0);
                }
                break;
        }

        var now = ctx.CurrentTime;
        if (IsStep)
        {
            roots.Sort();
            var current = EvaluateNumeric(ctx);
            var limit = Crossing.Later(now, until);
            foreach (var root in roots)
            {
                if (Crossing.FirstAround(now, limit, root, time => NumericAt(ctx, time) != current) is { } changed) return changed;
            }
            return until;
        }
        foreach (var root in roots)
        {
            until = Crossing.Earlier(until, Crossing.Later(now, SimTime.FromMilliseconds(now.Milliseconds + (long)Math.Floor(root))));
        }
        return until;
    }
}
