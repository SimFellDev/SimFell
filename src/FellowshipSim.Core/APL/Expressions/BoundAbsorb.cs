namespace FellowshipSim.Core.APL.Expressions;

internal sealed class BoundAbsorb(bool member) : BoundNumeric
{
    private PartyMember Of(SimulationContext ctx) => member ? PropertyExpression.MemberOf(ctx) : ctx.HeroMember;

    public override double EvaluateNumeric(SimulationContext ctx) => Of(ctx).AbsorbAmount(ctx.CurrentTime);

    internal override SimTime Until(SimulationContext ctx)
    {
        var now = ctx.CurrentTime;
        var absorbs = Of(ctx).Absorbs;
        var first = SimTime.Infinite;
        for (int i = 0; i < absorbs.Count; i++)
        {
            if (absorbs[i].IsActive(now) && absorbs[i].EndTime < first) first = absorbs[i].EndTime;
        }
        return first;
    }

    internal override double NumericAt(SimulationContext ctx, SimTime time) => Of(ctx).AbsorbAmount(time);
}
