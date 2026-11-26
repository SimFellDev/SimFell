namespace FellowshipSim.Core.APL.Expressions;

/// <summary>
/// The sum of the amounts left on a party member's absorbs: the hero's (<c>absorb</c>), or with <paramref name="member"/>
/// the member <c>member.*</c> reads (<c>member.absorb</c>). A hit or a new absorb changes it in an event, and an absorb
/// ends at its end time with no event, so the value breaks at the first end of an active absorb.
/// </summary>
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
