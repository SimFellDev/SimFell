namespace FellowshipSim.Core.APL.Expressions;

internal sealed class BoundIncomingDamage(PropertyExpression.IncomingDamageValue value, SimTime window) : BoundNumeric
{
    public override double EvaluateNumeric(SimulationContext ctx) => NumericAt(ctx, ctx.CurrentTime);

    internal override SimTime Until(SimulationContext ctx) => value.Leaves(ctx, window);

    internal override double NumericAt(SimulationContext ctx, SimTime time) => value.At(ctx, time, window);
}
